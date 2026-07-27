using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Extensions;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Metrics;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Repositories;
using DataPdAI.Gateway.Services;
using DataPdAI.Gateway.Streaming;

using Microsoft.EntityFrameworkCore;

using Prometheus;

using Serilog;

using System.Text.Encodings.Web;
using System.Text.Json;


// ====================================================
// Builder
// ====================================================

var builder = WebApplication.CreateBuilder(args);


// ====================================================
// Serilog
// ====================================================

Log.Logger =
    new LoggerConfiguration()

        .Enrich.FromLogContext()

        .Enrich.WithProperty(
            "Application",
            "DataPdAI.Gateway")

        .Enrich.WithProperty(
            "Environment",
            builder.Environment.EnvironmentName)

        .WriteTo.Console()

        .WriteTo.File(
            "logs/gateway-.log",
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 30)

        .CreateLogger();


builder.Host.UseSerilog();


// ====================================================
// Controllers
// ====================================================

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Encoder =
            JavaScriptEncoder.UnsafeRelaxedJsonEscaping;

        options.JsonSerializerOptions.PropertyNamingPolicy =
            JsonNamingPolicy.CamelCase;

        options.JsonSerializerOptions.WriteIndented =
            false;
    });


builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen();


// ====================================================
// Configuration
// ====================================================

builder.Services.Configure<GatewayOptions>(
    builder.Configuration.GetSection(
        GatewayOptions.SectionName));


builder.Services.Configure<ClusterOptions>(
    builder.Configuration.GetSection(
        ClusterOptions.SectionName));


builder.Services.Configure<CircuitBreakerOptions>(
    builder.Configuration.GetSection(
        CircuitBreakerOptions.SectionName));


builder.Services.Configure<ApiKeyOptions>(
    builder.Configuration.GetSection(
        ApiKeyOptions.SectionName));


builder.Services.Configure<ModelRoutingOptions>(
    builder.Configuration.GetSection(
        ModelRoutingOptions.SectionName));


builder.Services.Configure<RateLimitOptions>(
    builder.Configuration.GetSection(
        RateLimitOptions.SectionName));


// ====================================================
// PostgreSQL
// ====================================================

builder.Services.AddDbContext<GatewayDbContext>(
    options =>
    {
        options.UseNpgsql(
            builder.Configuration
                .GetConnectionString(
                    "GatewayDatabase"));
    });


// ====================================================
// Health
// ====================================================

builder.Services
    .AddHealthChecks();


// ====================================================
// Metrics
// ====================================================

builder.Services.AddSingleton<
    GatewayMetricsCollector>();


builder.Services.AddSingleton<
    IMetricsService,
    MetricsService>();


// ====================================================
// Gateway Core
// ====================================================

builder.Services.AddSingleton<
    INodeManager,
    NodeManager>();


builder.Services.AddSingleton<
    INodeFactory,
    NodeFactory>();


builder.Services.AddSingleton<
    IModelRouter,
    ModelRouter>();


builder.Services.AddSingleton<
    IModelParser,
    ModelParser>();


builder.Services.AddSingleton<
    IModelRegistry,
    ModelRegistry>();


builder.Services.AddSingleton<
    IResponseCapture,
    ResponseCapture>();


builder.Services.AddSingleton<
    IUsageParser,
    OpenAIUsageParser>();


// Database backed usage storage
builder.Services.AddScoped<
    IUsageStore,
    UsageRepository>();


// IMPORTANT FIX
builder.Services.AddScoped<
    IUsageAnalyticsService,
    UsageAnalyticsService>();


builder.Services.AddSingleton<
    IApiKeyStore,
    MemoryApiKeyStore>();


builder.Services.AddSingleton<
    IRateLimiter,
    RateLimiterService>();


builder.Services.AddSingleton<
    IRequestQueue,
    RequestQueueService>();


builder.Services.AddSingleton<
    ILoadBalancer,
    LeastBusyLoadBalancer>();


builder.Services.AddSingleton<
    IRetryPolicy,
    DefaultRetryPolicy>();


builder.Services.AddSingleton<
    ICircuitBreaker,
    CircuitBreakerService>();


// ====================================================
// Streaming
// ====================================================

builder.Services.AddSingleton<
    IStreamProcessor,
    SseStreamProcessor>();


builder.Services.AddSingleton<
    StreamMetrics>();


// ====================================================
// OpenAI Compatible API
// ====================================================

builder.Services.AddSingleton<
    IOpenAIRequestParser,
    OpenAIRequestParser>();


// ====================================================
// Gateway Service
// ====================================================

builder.Services.AddScoped<
    IGatewayService,
    GatewayService>();


builder.Services.AddScoped<
    IRequestBuilder,
    RequestBuilder>();


// ====================================================
// Health Monitor
// ====================================================

builder.Services.AddSingleton<
    IHealthService,
    HealthService>();


builder.Services.AddHostedService<
    HealthMonitorBackgroundService>();


// ====================================================
// HTTP Clients
// ====================================================

builder.Services.AddHttpClient<
    IRequestProxy,
    RequestProxy>(client =>
    {
        client.Timeout =
            TimeSpan.FromMinutes(10);

    })
.ConfigurePrimaryHttpMessageHandler(() =>
{
    return new HttpClientHandler
    {
        AllowAutoRedirect = false,

        AutomaticDecompression =
            System.Net.DecompressionMethods.All
    };
});


builder.Services.AddHttpClient(
    "NodeClient",
    client =>
    {
        client.Timeout =
            TimeSpan.FromSeconds(5);
    });


builder.Services.AddSingleton<INodeClient>(sp =>
{
    var factory =
        sp.GetRequiredService<IHttpClientFactory>();

    var client =
        factory.CreateClient(
            "NodeClient");

    var logger =
        sp.GetRequiredService<
            ILogger<NodeClient>>();

    return new NodeClient(
        client,
        logger);
});


// ====================================================
// Build
// ====================================================

var app =
    builder.Build();


// ====================================================
// Startup Logging
// ====================================================

var lifetime =
    app.Services.GetRequiredService<IHostApplicationLifetime>();


lifetime.ApplicationStarted.Register(() =>
{
    Log.Information(
        "DataPdAI Gateway started successfully");
});


lifetime.ApplicationStopping.Register(() =>
{
    Log.Information(
        "DataPdAI Gateway stopping");
});


// ====================================================
// Pipeline
// ====================================================

app.UseGlobalExceptionHandling();

app.UseRequestId();

app.UseSerilogRequestLogging();


if (app.Environment.IsDevelopment())
{
    app.UseSwagger();

    app.UseSwaggerUI();
}


app.UseRouting();


app.UseApiKeyAuthentication();

app.UseRateLimit();


app.UseHttpMetrics();


app.UseAuthorization();


// ====================================================
// Endpoints
// ====================================================

app.MapControllers();

app.MapMetrics();

app.MapHealthChecks(
    "/health");



try
{
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(
        ex,
        "Gateway terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}