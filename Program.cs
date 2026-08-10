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

// ==================================================
// ASP.NET Core
// ==================================================

builder.Services.AddProblemDetails();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy
            .AllowAnyOrigin()
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.AddControllers();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        var jwtKey = builder.Configuration["Jwt:Key"];

        if (string.IsNullOrWhiteSpace(jwtKey))
            throw new InvalidOperationException("JWT key is not configured.");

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
    });

builder.Services.AddAuthorization();

builder.Services.AddEndpointsApiExplorer();

// ==================================================
// Swagger
// ==================================================

builder.Services.AddSwaggerGen(options =>
{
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

builder.Services.AddHttpClient<IRequestProxy, RequestProxy>(
    client =>
    {
        client.Timeout = TimeSpan.FromMinutes(5);
    });

// ==================================================
// Gateway Core
// ==================================================

builder.Services.AddScoped<IGatewayService, GatewayService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<JwtService>();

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

// Temporary memory api key store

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

    await DatabaseSeeder.SeedAsync(dbContext);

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

app.UseSwagger();

app.UseSwaggerUI();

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
