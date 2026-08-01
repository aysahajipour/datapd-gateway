using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Metrics;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Repositories;
using DataPdAI.Gateway.Services;
using DataPdAI.Gateway.Streaming;
using Microsoft.EntityFrameworkCore;
using Serilog;
using DataPdAI.Gateway.Middleware;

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

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen();

// ==================================================
// Database
// ==================================================

builder.Services.AddDbContext<GatewayDbContext>(options =>
{
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("GatewayDatabase"));
});

// ==================================================
// HttpClient
// ==================================================

builder.Services.AddHttpClient("NodeClient", client =>
{
    client.Timeout = TimeSpan.FromMinutes(5);
});

// ==================================================
// Gateway Core
// ==================================================

builder.Services.AddScoped<IGatewayService, GatewayService>();

builder.Services.AddScoped<IUsageStore, UsageRepository>();

builder.Services.AddScoped<IApiKeyRepository, ApiKeyRepository>();

builder.Services.AddScoped<IApiKeyService, ApiKeyService>();

builder.Services.AddScoped<IModelRegistry, ModelRegistry>();

// فعلاً از Memory Store استفاده می‌کنیم
builder.Services.AddSingleton<IApiKeyStore, MemoryApiKeyStore>();

// ==================================================
// Node Management
// ==================================================

builder.Services.AddSingleton<INodeFactory, NodeFactory>();

builder.Services.AddSingleton<INodeManager, NodeManager>();

// ==================================================
// Load Balancing
// ==================================================

builder.Services.AddSingleton<ILoadBalancer, RoundRobinLoadBalancer>();

// ==================================================
// Routing
// ==================================================

builder.Services.AddSingleton<IModelRouter, ModelRouter>();

builder.Services.AddSingleton<IModelParser, ModelParser>();

// ==================================================
// Request Pipeline
// ==================================================

builder.Services.AddSingleton<IRequestBuilder, RequestBuilder>();

builder.Services.AddSingleton<IRequestProxy, RequestProxy>();

builder.Services.AddSingleton<IResponseCapture, ResponseCapture>();

builder.Services.AddSingleton<IStreamProcessor, SseStreamProcessor>();

// ==================================================
// Reliability
// ==================================================

builder.Services.AddSingleton<IRetryPolicy, DefaultRetryPolicy>();

builder.Services.AddSingleton<ICircuitBreaker, CircuitBreakerService>();

// ==================================================
// Queue
// ==================================================

builder.Services.AddSingleton<IRequestQueue, RequestQueueService>();

builder.Services.AddSingleton<IUsageQueue, UsageQueue>();

// ==================================================
// Usage
// ==================================================

builder.Services.AddSingleton<IUsageParser, OpenAIUsageParser>();

// ==================================================
// Metrics
// ==================================================

builder.Services.AddSingleton<IMetricsService, MetricsService>();

builder.Services.AddSingleton<GatewayMetricsCollector>();

builder.Services.AddSingleton<StreamMetrics>();

// ==================================================
// Background Workers
// ==================================================

builder.Services.AddHostedService<UsageBackgroundWorker>();

// ==================================================
// Build
// ==================================================

var app = builder.Build();

// ==================================================
// Middleware
// ==================================================

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseSerilogRequestLogging();

app.UseCors();

app.UseMiddleware<ApiKeyAuthenticationMiddleware>();

// API Key Authentication
app.UseMiddleware<DataPdAI.Gateway.Middleware.ApiKeyAuthenticationMiddleware>();

// بعداً JWT اضافه می‌شود
// app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

app.Run();