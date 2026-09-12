using DataPdAI.Gateway.Middleware;

namespace DataPdAI.Gateway.Extensions;


public static class MiddlewareExtensions
{


    public static IApplicationBuilder UseRequestId(
        this IApplicationBuilder app)
    {
        return app.UseMiddleware<RequestIdMiddleware>();
    }



    public static IApplicationBuilder UseRateLimit(
        this IApplicationBuilder app)
    {
        return app.UseMiddleware<RateLimitMiddleware>();
    }


}
