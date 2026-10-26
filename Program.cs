using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Services;
using DataPdAI.Gateway.Services.Sms;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Metrics;
using DataPdAI.Gateway.Middleware;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Seed;
using DataPdAI.Gateway.Persistence.Repositories;
using DataPdAI.Gateway.Streaming;

using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.Net;
using System.Text;

using Prometheus;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

// ==================================================
// Serilog
// ==================================================

builder.Host.UseSerilog((context, configuration) =>
{
    configuration
        .ReadFrom.Configuration(context.Configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console();
});

// ==================================================
// Configuration
// ==================================================

builder.Services.Configure<ClusterOptions>(
    builder.Configuration.GetSection("Cluster"));

builder.Services.Configure<ModelRoutingOptions>(
    builder.Configuration.GetSection("ModelRouting"));

builder.Services.Configure<GatewayOptions>(
    builder.Configuration.GetSection("Gateway"));

builder.Services.Configure<CircuitBreakerOptions>(
    builder.Configuration.GetSection("CircuitBreaker"));

builder.Services.Configure<RetryOptions>(
    builder.Configuration.GetSection("Retry"));

builder.Services.Configure<RateLimitOptions>(
    builder.Configuration.GetSection("RateLimit"));

builder.Services.Configure<ApiKeyOptions>(
    builder.Configuration.GetSection("ApiKey"));

builder.Services.Configure<SmsOptions>(
    builder.Configuration.GetSection(SmsOptions.SectionName));

builder.Services.Configure<OtpOptions>(
    builder.Configuration.GetSection(OtpOptions.SectionName));

builder.Services.Configure<GoogleAuthenticationOptions>(
    builder.Configuration.GetSection(GoogleAuthenticationOptions.SectionName));

builder.Services.Configure<SecurityOptions>(
    builder.Configuration.GetSection(SecurityOptions.SectionName));

builder.Services.Configure<SwaggerOptions>(
    builder.Configuration.GetSection(SwaggerOptions.SectionName));

builder.Services.Configure<WebSearchOptions>(
    builder.Configuration.GetSection(WebSearchOptions.SectionName));

var swaggerOptions = builder.Configuration
    .GetSection(SwaggerOptions.SectionName)
    .Get<SwaggerOptions>()
    ?? new SwaggerOptions();

if (builder.Environment.IsProduction())
{
    // OTP without a live SMS transport means nobody can register or reset a password.
    if (builder.Configuration.GetValue("Otp:Enabled", false) &&
        !builder.Configuration.GetValue("Sms:Enabled", false))
    {
        throw new InvalidOperationException(
            "Otp:Enabled=true requires Sms:Enabled=true in Production.");
    }
}

// ==================================================
// ASP.NET Core
// ==================================================

builder.Services.AddProblemDetails();

var corsOrigins =
    builder.Configuration
        .GetSection("Cors:AllowedOrigins")
        .Get<string[]>()
    ?? Array.Empty<string>();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        if (corsOrigins.Length > 0)
        {
            policy
                .WithOrigins(corsOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
        else if (builder.Environment.IsDevelopment())
        {
            policy
                .WithOrigins(
                    "http://localhost:3000",
                    "http://localhost:5173",
                    "http://127.0.0.1:3000",
                    "http://127.0.0.1:5173")
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
        else
        {
            // Production with no configured origins: deny cross-origin by default.
            policy
                .SetIsOriginAllowed(_ => false)
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
    });
});

builder.Services.AddControllers();

var jwtKey = JwtKeyValidator.Validate(
    builder.Configuration["Jwt:Key"],
    builder.Environment.IsDevelopment());

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtKey)),

            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],

            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"],

            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };

        // Inference clients send API keys via Bearer/X-API-Key. Those are not JWTs.
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var header = context.Request.Headers.Authorization.ToString();
                if (header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                {
                    var token = header["Bearer ".Length..].Trim();
                    if (token.Count(c => c == '.') != 2)
                        context.NoResult();
                }

                return Task.CompletedTask;
            },
            OnTokenValidated = async context =>
            {
                var idClaim = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var accounts = context.HttpContext.RequestServices.GetRequiredService<GatewayDbContext>();
                var account = Guid.TryParse(idClaim, out var accountId)
                    ? await accounts.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == accountId && u.IsActive && u.DeletedAt == null, context.HttpContext.RequestAborted)
                    : null;
                if (account is null)
                {
                    context.Fail("Account is inactive or missing.");
                    return;
                }
                if (context.Principal!.IsInRole(SecurityOptions.AdminRole) &&
                    !context.HttpContext.RequestServices.GetRequiredService<JwtService>().IsAdminUser(account))
                {
                    context.Fail("Administrative access has changed; sign in again.");
                    return;
                }
                var jti = context.Principal?.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Jti)?.Value
                    ?? context.Principal?.FindFirst("jti")?.Value;
                if (string.IsNullOrWhiteSpace(jti))
                    jti = null;

                var revocation = context.HttpContext.RequestServices
                    .GetRequiredService<ITokenRevocationService>();
                if (jti is not null && await revocation.IsRevokedAsync(jti, context.HttpContext.RequestAborted))
                {
                    context.Fail("Token has been revoked.");
                    return;
                }
                // A valid existing session picks up an administrative promotion from
                // the database. Never trust a client-stored flag or require a new JWT.
                if (!context.Principal!.IsInRole(SecurityOptions.AdminRole) &&
                    context.HttpContext.RequestServices.GetRequiredService<JwtService>().IsAdminUser(account) &&
                    context.Principal.Identity is System.Security.Claims.ClaimsIdentity identity)
                    identity.AddClaim(new System.Security.Claims.Claim(identity.RoleClaimType, SecurityOptions.AdminRole));
            }
        };
    })
    .AddConfiguredGoogleAuthentication(builder.Configuration);

builder.Services.AddAuthorization();
builder.Services.AddScoped<AdminAccessService>();

builder.Services.AddEndpointsApiExplorer();

// ==================================================
// Swagger
// ==================================================

builder.Services.AddSwaggerGen(options =>
{
    options.SchemaFilter<DataPdAI.Gateway.Services.SwaggerSchemaFilter>();
    options.OperationFilter<DataPdAI.Gateway.Swagger.GatewaySwaggerAuthOperationFilter>();

    options.AddSecurityDefinition(
        "Bearer",
        new Microsoft.OpenApi.OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = Microsoft.OpenApi.SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = Microsoft.OpenApi.ParameterLocation.Header,
            Description = "Enter your JWT token. Example: Bearer {token}"
        });

    options.AddSecurityRequirement(document =>
        new Microsoft.OpenApi.OpenApiSecurityRequirement
        {
            [new Microsoft.OpenApi.OpenApiSecuritySchemeReference(
                "Bearer",
                document)] = new List<string>()
        });
});
// ==================================================
// Database
// ==================================================

builder.Services.AddDbContext<GatewayDbContext>(options =>
{
    options.UseNpgsql(
        builder.Configuration
            .GetConnectionString("GatewayDatabase"));
});

// ==================================================
// HttpClient
// ==================================================

builder.Services.AddHttpClient("NodeClient", client =>
{
    var healthTimeout = builder.Configuration.GetValue("Gateway:HealthCheckIntervalSeconds", 5);
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(healthTimeout, 5, 30));
});

builder.Services.AddHttpClient("MathEngine", client =>
{
    var baseUrl = builder.Configuration["Math:BaseUrl"] ?? "http://vitmeet-math:8080";
    client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(10);
});

builder.Services.AddHttpClient<IRequestProxy, RequestProxy>(
    client =>
    {
        var timeout = builder.Configuration.GetValue("Gateway:RequestTimeoutSeconds", 120);
        client.Timeout = TimeSpan.FromSeconds(Math.Max(30, timeout));
    });

// ==================================================
// Authentication: OTP / SMS / Google
// ==================================================

var smsOptions = builder.Configuration
    .GetSection(SmsOptions.SectionName)
    .Get<SmsOptions>() ?? new SmsOptions();

// Real SMS.ir traffic only when Sms:Enabled=true AND Provider=SmsIr.
// Otherwise DisabledSmsSender — nothing leaves the process and the app still starts.
if (smsOptions.Enabled && smsOptions.IsLocalFileProvider)
{
    if (!builder.Environment.IsDevelopment())
        throw new InvalidOperationException("LocalFile SMS is Development-only.");

    builder.Services.AddSingleton<ISmsSender, LocalFileSmsSender>();
}
else if (smsOptions.Enabled && smsOptions.IsSmsIrProvider)
{
    if (string.IsNullOrWhiteSpace(smsOptions.ApiKey) || smsOptions.TemplateId is null or <= 0)
    {
        throw new InvalidOperationException(
            "Sms:Enabled=true with Provider=SmsIr requires Sms:ApiKey and Sms:TemplateId (use env Sms__ApiKey).");
    }

    builder.Services.AddHttpClient<ISmsSender, SmsIrSender>((sp, client) =>
    {
        var sms = sp.GetRequiredService<IOptions<SmsOptions>>().Value;
        client.Timeout = TimeSpan.FromSeconds(sms.TimeoutSeconds <= 0 ? 15 : sms.TimeoutSeconds);
    });
}
else
{
    builder.Services.AddScoped<ISmsSender, DisabledSmsSender>();
}

// ==================================================
// Gateway Core
// ==================================================

builder.Services.AddScoped<IGatewayService, GatewayService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<JwtService>();
builder.Services.AddScoped<ITokenRevocationService, TokenRevocationService>();
builder.Services.AddScoped<IOtpService, OtpService>();
builder.Services.AddScoped<IPhoneLinkTicketService, PhoneLinkTicketService>();
builder.Services.AddHttpClient(GoogleIdTokenValidator.HttpClientName, client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddScoped<IGoogleIdTokenValidator, GoogleIdTokenValidator>();
builder.Services.AddScoped<IGoogleAuthService, GoogleAuthService>();

// ==================================================
// WebSearch (opt-in per request via web_search: {"enabled": true})
// ==================================================

var webSearchOptions = builder.Configuration
    .GetSection(WebSearchOptions.SectionName)
    .Get<WebSearchOptions>() ?? new WebSearchOptions();

webSearchOptions.Validate();

builder.Services.AddScoped<IWebSearchAugmenter, WebSearchAugmenter>();

if (webSearchOptions.Enabled)
{
    builder.Services.AddHttpClient<IWebSearchClient, WebSearchClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(webSearchOptions.EffectiveTimeoutSeconds + 5);
        })
        // Following redirects would resend the secret header to whatever host the upstream names.
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false
        })
        // The default HttpClient loggers write the request URI, which contains the user's query.
        .RemoveAllLoggers();
}

builder.Services.AddScoped<IUsageStore, UsageRepository>();

builder.Services.AddScoped<
    IUsageAnalyticsService,
    UsageAnalyticsService>();

builder.Services.AddScoped<
    IAdminService,
    AdminService>();

builder.Services.AddScoped<IApiKeyRepository, ApiKeyRepository>();

builder.Services.AddScoped<IApiKeyService, ApiKeyService>();

builder.Services.AddScoped<IGpuNodeRepository, GpuNodeRepository>();

builder.Services.AddScoped<IModelRegistry, ModelRegistry>();

builder.Services.AddScoped<
    IApiKeyStore,
    DatabaseApiKeyStore>();

// ==================================================
// Node Management
// ==================================================

builder.Services.AddSingleton<INodeFactory, NodeFactory>();

builder.Services.AddSingleton<INodeManager, NodeManager>();

builder.Services.AddSingleton<
    INodeMonitoringService,
    NodeMonitoringService>();

builder.Services.AddSingleton<
    INodeClient,
    NodeClient>();

builder.Services.AddScoped<
    IHealthService,
    HealthService>();

// ==================================================
// Load Balancing
// ==================================================

builder.Services.AddSingleton<
    ILoadBalancer,
    RoundRobinLoadBalancer>();

// ==================================================
// Model Routing
// ==================================================

builder.Services.AddSingleton<
    IModelRouter,
    ModelRouter>();

builder.Services.AddSingleton<
    IModelParser,
    ModelParser>();

// ==================================================
// Request Pipeline
// ==================================================

builder.Services.AddSingleton<
    IRequestBuilder,
    RequestBuilder>();

builder.Services.AddSingleton<
    IResponseCapture,
    ResponseCapture>();

builder.Services.AddSingleton<
    IStreamProcessor,
    SseStreamProcessor>();

// ==================================================
// Reliability
// ==================================================

builder.Services.AddSingleton<
    IRetryPolicy,
    DefaultRetryPolicy>();

builder.Services.AddSingleton<
    ICircuitBreaker,
    CircuitBreakerService>();

builder.Services.AddSingleton<
    IRateLimiter,
    RateLimiterService>();

// ==================================================
// Queue
// ==================================================

builder.Services.AddSingleton<
    IRequestQueue,
    RequestQueueService>();

builder.Services.AddSingleton<
    IUsageQueue,
    UsageQueue>();

// ==================================================
// Usage
// ==================================================

builder.Services.AddSingleton<
    IUsageParser,
    OpenAIUsageParser>();

// ==================================================
// Metrics
// ==================================================

builder.Services.AddSingleton<
    IMetricsService,
    MetricsService>();

builder.Services.AddSingleton<
    GatewayMetricsCollector>();

builder.Services.AddSingleton<
    StreamMetrics>();

// ==================================================
// Background Workers
// ==================================================

builder.Services.AddHostedService<
    NodeHealthBackgroundWorker>();

builder.Services.AddHostedService<
    UsageBackgroundWorker>();

// ==================================================
// Build
// ==================================================

var app = builder.Build();

// ==================================================
// Database Seed + Load Nodes
// ==================================================

using (var scope = app.Services.CreateScope())
{
    var dbContext =
        scope.ServiceProvider
            .GetRequiredService<GatewayDbContext>();

    await DatabaseSeeder.SeedAsync(
        dbContext,
        scope.ServiceProvider.GetRequiredService<IConfiguration>());

    var nodeManager =
        scope.ServiceProvider
            .GetRequiredService<INodeManager>();

    await nodeManager.LoadNodesFromDatabaseAsync();
}

// Initialize custom metrics

app.Services
    .GetRequiredService<GatewayMetricsCollector>();

// ==================================================
// Middleware Pipeline
// ==================================================

app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor |
                       ForwardedHeaders.XForwardedProto |
                       ForwardedHeaders.XForwardedHost,
    KnownNetworks = { new Microsoft.AspNetCore.HttpOverrides.IPNetwork(IPAddress.Parse("172.18.0.0"), 16) }
});

app.UseExceptionHandler();

var swaggerEnabled =
    swaggerOptions.IsEnabledForEnvironment(
        builder.Environment.IsDevelopment());

if (swaggerEnabled)
{
    app.UseSwagger();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/swagger/v1/swagger.json",
            "DataPdAI Gateway API v1");

        options.RoutePrefix = "swagger";
    });
}
app.UseSerilogRequestLogging();

app.UseCors();

// ================================
// Security Pipeline
// ================================

app.UseMiddleware<ApiKeyAuthenticationMiddleware>();

app.UseMiddleware<ModelAuthorizationMiddleware>();

app.UseMiddleware<RateLimitMiddleware>();

// ================================
// Metrics
// ================================

app.UseHttpMetrics();

// ================================
// Endpoints
// ================================

app.UseAuthentication();

app.UseAuthorization();
app.UseMiddleware<AdminPermissionsMiddleware>();

app.UseMiddleware<UserQuotaMiddleware>();

app.MapControllers();

var enableMetrics = builder.Configuration.GetValue("Gateway:EnableMetrics", false);
if (enableMetrics)
{
    // Prometheus scrape endpoint. Keep off unless explicitly enabled;
    // restrict by network when turned on.
    app.MapMetrics();
}

app.Run();

public partial class Program { }
