using DataPdAI.Gateway.Interfaces;
using Microsoft.AspNetCore.Http;

namespace DataPdAI.Gateway.Middleware;

public sealed class RateLimitMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IRateLimiter _rateLimiter;
    private readonly ILogger<RateLimitMiddleware> _logger;

    public RateLimitMiddleware(
        RequestDelegate next,
        IRateLimiter rateLimiter,
        ILogger<RateLimitMiddleware> logger)
    {
        _next = next;
        _rateLimiter = rateLimiter;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        //----------------------------------------------------
        // Public endpoints
        //----------------------------------------------------

        if (IsPublicEndpoint(context.Request.Path))
        {
            await _next(context);
            return;
        }

        //----------------------------------------------------
        // Read API Key
        //----------------------------------------------------

        if (!context.Request.Headers.TryGetValue(
                "X-API-Key",
                out var apiKeyHeader))
        {
            await _next(context);
            return;
        }

        var apiKey = apiKeyHeader.ToString();

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            await _next(context);
            return;
        }

        //----------------------------------------------------
        // Rate Limit
        //----------------------------------------------------

        if (!_rateLimiter.AllowRequest(apiKey))
        {
            _logger.LogWarning(
                "Rate limit exceeded. Client={Client} IP={IP}",
                MaskKey(apiKey),
                context.Connection.RemoteIpAddress);

            context.Response.StatusCode =
                StatusCodes.Status429TooManyRequests;

            context.Response.ContentType =
                "application/json";

            context.Response.Headers["Retry-After"] = "60";

            await context.Response.WriteAsJsonAsync(
                new
                {
                    error = new
                    {
                        message = "Rate limit exceeded.",
                        type = "rate_limit_error"
                    }
                });

            return;
        }

        var acquired = true;

        try
        {
            await _next(context);
        }
        finally
        {
            if (acquired)
            {
                _rateLimiter.ReleaseRequest(apiKey);
            }
        }
    }

    private static bool IsPublicEndpoint(
        PathString path)
    {
        return
            path.StartsWithSegments("/swagger") ||
            path.StartsWithSegments("/metrics") ||
            path.StartsWithSegments("/health");
    }

    private static string MaskKey(string key)
    {
        if (key.Length <= 8)
            return "***";

        return $"{key[..4]}****{key[^4..]}";
    }
}