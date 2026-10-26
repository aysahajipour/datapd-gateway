using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using DataPdAI.Gateway.Security;

namespace DataPdAI.Gateway.Middleware;

public sealed class RateLimitMiddleware
{
    private readonly RequestDelegate _next;


    public RateLimitMiddleware(
        RequestDelegate next)
    {
        _next = next;
    }



    public async Task InvokeAsync(
        HttpContext context,
        IRateLimiter rateLimiter)
    {
        if (GatewayAuthPaths.IsSessionIntrospection(context.Request.Path) || context.Request.Path.Equals("/api/telemetry/features", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        // ApiKeyAuthenticationMiddleware stores the authenticated client model.
        // If absent, treat as anonymous bucket.
        var apiClient =
            context.Items.TryGetValue(
                "ApiClient",
                out var clientObj)
                ? clientObj as ApiKey
                : null;

        var apiKey =
            apiClient != null
                ? $"client:{apiClient.Id:N}"
                : "anonymous";



        var result =
            rateLimiter.CheckRequest(
                apiKey);




        context.Response.Headers.Append(
            "X-RateLimit-Limit",
            result.Limit.ToString());



        context.Response.Headers.Append(
            "X-RateLimit-Remaining",
            result.Remaining.ToString());




        if (!result.Allowed)
        {

            context.Response.Headers.Append(
                "Retry-After",
                result.RetryAfterSeconds.ToString());


            context.Response.StatusCode =
                StatusCodes.Status429TooManyRequests;



            await context.Response.WriteAsJsonAsync(
                new
                {
                    error = new
                    {
                        message =
                            "Rate limit exceeded.",

                        type =
                            "rate_limit_error",

                        retry_after =
                            result.RetryAfterSeconds
                    }
                });


            return;
        }




        try
        {
            await _next(context);
        }
        finally
        {
            rateLimiter.ReleaseRequest(apiKey);
        }
    }
}
