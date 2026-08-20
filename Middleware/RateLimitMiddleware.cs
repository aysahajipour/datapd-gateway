using DataPdAI.Gateway.Interfaces;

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

        if (IsExempt(context.Request.Path))
        {
            await _next(context);
            return;
        }

        var apiKey =
            context.Items.TryGetValue(
                "ApiKey",
                out var key)

                ? key?.ToString() ?? "anonymous"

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

    private static bool IsExempt(PathString path) =>
        path.StartsWithSegments("/health")
        || path.StartsWithSegments("/swagger")
        || path.StartsWithSegments("/metrics");
}