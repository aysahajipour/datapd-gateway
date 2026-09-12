namespace DataPdAI.Gateway.Middleware;

public static class RequestIdMiddlewareExtensions
{
    public static IApplicationBuilder UseRequestId(
        this IApplicationBuilder app)
    {
        return app.UseMiddleware<RequestIdMiddleware>();
    }
}
