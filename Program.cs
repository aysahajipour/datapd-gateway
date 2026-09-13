using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Services;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Metrics;
using DataPdAI.Gateway.Middleware;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Seed;
using DataPdAI.Gateway.Persistence.Repositories;
using DataPdAI.Gateway.Streaming;

using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;

using Prometheus;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Local file then environment — env must win for ConnectionStrings etc.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);
builder.Configuration.AddEnvironmentVariables();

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
    var apiKeyEnabled = builder.Configuration.GetValue("ApiKey:Enabled", true);
    if (!apiKeyEnabled)
    {
        throw new InvalidOperationException(
            "ApiKey:Enabled must be true in Production.");
    }

    var gatewayDatabase = builder.Configuration.GetConnectionString("GatewayDatabase");
    if (string.IsNullOrWhiteSpace(gatewayDatabase))
    {
        throw new InvalidOperationException(
            "ConnectionStrings:GatewayDatabase is required in Production.");
    }
}

// ==================================================
// ASP.NET Core
// ==================================================

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        if (!builder.Environment.IsDevelopment())
        {
            context.ProblemDetails.Detail = null;
            context.ProblemDetails.Instance = null;
        }
    };
});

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
            policy
                .SetIsOriginAllowed(_ => false)
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
    });
});

builder.Services.AddControllers();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        var jwtKey = builder.Configuration["Jwt:Key"];

        if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
            throw new InvalidOperationException("Jwt:Key must be at least 32 characters.");

        if (builder.Environment.IsProduction() &&
            jwtKey.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Jwt:Key must be replaced with a production secret.");
        }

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
    })
    .AddConfiguredGoogleAuthentication(builder.Configuration);

builder.Services.AddAuthorization();

builder.Services.AddEndpointsApiExplorer();

// ==================================================
// Swagger
// ==================================================

builder.Services.AddSwaggerGen(options =>
{
    // /v1/* uses API keys via Authorization: Bearer sk_live_...
    options.AddSecurityDefinition(
        "ApiKey",
        new Microsoft.OpenApi.OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = Microsoft.OpenApi.SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "API Key",
            In = Microsoft.OpenApi.ParameterLocation.Header,
            Description =
                "Gateway API key for /v1/* endpoints. " +
                "Paste the plaintext key only (Swagger adds Bearer). " +
                "Example value: sk_live_..."
        });

    // Admin surfaces use JWT with role Admin
    options.AddSecurityDefinition(
        "Bearer",
        new Microsoft.OpenApi.OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = Microsoft.OpenApi.SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = Microsoft.OpenApi.ParameterLocation.Header,
            Description =
                "Admin JWT for /api/admin/*, /api/nodes, /api/load-balancer, /admin/*. " +
                "Obtain via POST /api/auth/login after Security:AdminEmails includes your email."
        });

    options.OperationFilter<DataPdAI.Gateway.Swagger.GatewaySwaggerAuthOperationFilter>();
});

// ==================================================
// Database
// ==================================================

builder.Services.AddDbContext<GatewayDbContext>(options =>
{
    options.UseSqlServer(
        builder.Configuration
            .GetConnectionString("GatewayDatabase"));
});

// ==================================================
// HttpClient
// ==================================================

builder.Services.AddHttpClient("NodeClient", client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
});

builder.Services.AddHttpClient("WebSearch", client =>
{
    client.Timeout = TimeSpan.FromSeconds(20);
});

builder.Services.AddHttpClient("WebSearchDecision", client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
});

builder.Services.AddHttpClient<IRequestProxy, RequestProxy>(
    client =>
    {
        client.Timeout = TimeSpan.FromMinutes(5);
    }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { MaxResponseDrainSize = 0 });

// ==================================================
// Gateway Core
// ==================================================

builder.Services.AddScoped<IGatewayService, GatewayService>();
builder.Services.AddScoped<IWebSearchService, WebSearchService>();
builder.Services.AddScoped<IWebPageFetcher, WebPageFetcher>();
builder.Services.AddScoped<IWebSearchOrchestrator, WebSearchOrchestrator>();
builder.Services.AddScoped<WebSearchDecisionService>();
builder.Services.AddScoped<WebSearchIntentService>();
builder.Services.AddScoped<NewsMetadataFetcher>();
builder.Services.AddScoped<IWebSearchQueryService, WebSearchQueryService>();

builder.Services.AddHttpClient("WebSearchQuery", client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<JwtService>();
builder.Services.AddScoped<IGoogleAuthService, GoogleAuthService>();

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

builder.Services.AddHttpContextAccessor();

builder.Services.AddSingleton<
    IResponseCapture,
    ResponseCapture>();

builder.Services.AddSingleton<
    IStreamUsageExtractor,
    StreamUsageExtractor>();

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

    // Local demos can retain their explicitly configured model catalog across restarts.
    // Existing deployments keep the previous seeding behavior by default.
    if (builder.Configuration.GetValue<bool>("Database:SeedOnStartup", true))
    {
        await DatabaseSeeder.SeedAsync(
            dbContext,
            scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
                .CreateLogger("DatabaseSeeder"));
    }
    else
    {
        await dbContext.Database.MigrateAsync();
    }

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

app.UseExceptionHandler();

if (swaggerOptions.Enabled || app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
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

app.MapControllers();

app.MapMetrics();

app.Run();
