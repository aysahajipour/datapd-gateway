using DataPdAI.Gateway.Middleware;

namespace DataPdAI.Gateway.Extensions;


public static class ExceptionHandlingExtensions
{

    public static IApplicationBuilder UseGlobalExceptionHandling(
        this IApplicationBuilder app)
    {
        return app.UseMiddleware<ExceptionHandlingMiddleware>();
    }

}
