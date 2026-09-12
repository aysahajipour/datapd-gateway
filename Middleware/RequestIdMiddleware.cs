using Serilog.Context;

namespace DataPdAI.Gateway.Middleware;

public sealed class RequestIdMiddleware
{
    private const string HeaderName = "X-Request-ID";

    private readonly RequestDelegate _next;

    public RequestIdMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var requestId =
            context.Request.Headers[HeaderName]
            .FirstOrDefault()
            ?? Guid.NewGuid().ToString("N");


        context.Response.Headers[HeaderName] = requestId;


        using (LogContext.PushProperty(
            "RequestId",
            requestId))
        {
            await _next(context);
        }
    }
}
