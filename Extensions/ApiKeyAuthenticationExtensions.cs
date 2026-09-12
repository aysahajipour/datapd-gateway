using DataPdAI.Gateway.Middleware;

namespace DataPdAI.Gateway.Extensions;


public static class ApiKeyAuthenticationExtensions
{

    public static IApplicationBuilder UseApiKeyAuthentication(
        this IApplicationBuilder app)
    {
        return app.UseMiddleware<ApiKeyAuthenticationMiddleware>();
    }

}
