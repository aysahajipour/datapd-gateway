using System.Diagnostics;

namespace DataPdAI.Gateway.Middleware;

public sealed class RequestIdMiddleware
{
    private const string HeaderName = "X-Request-ID";

    private readonly RequestDelegate _next;
    private readonly ILogger<RequestIdMiddleware> _logger;

    public RequestIdMiddleware(
        RequestDelegate next,
        ILogger<RequestIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        //--------------------------------------------------
        // Request Id
        //--------------------------------------------------

        var requestId =
            context.Request.Headers.TryGetValue(
                HeaderName,
                out var existingId)
            ? existingId.ToString()
            : Activity.Current?.Id
              ?? Guid.NewGuid().ToString("N");

        context.TraceIdentifier = requestId;

        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = requestId;
            return Task.CompletedTask;
        });

        using var scope =
            _logger.BeginScope(new Dictionary<string, object>
            {
                ["RequestId"] = requestId
            });

        var stopwatch = Stopwatch.StartNew();

        _logger.LogInformation(
            "Request started {Method} {Path}",
            context.Request.Method,
            context.Request.Path);

        try
        {
            await _next(context);
        }
        finally
        {
            stopwatch.Stop();

            _logger.LogInformation(
                "Request finished {Method} {Path} Status={StatusCode} Duration={Duration}ms",
                context.Request.Method,
                context.Request.Path,
                context.Response.StatusCode,
                stopwatch.ElapsedMilliseconds);
        }
    }
}