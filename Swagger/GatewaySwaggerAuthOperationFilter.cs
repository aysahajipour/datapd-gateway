using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace DataPdAI.Gateway.Swagger;

/// <summary>
/// Attaches OpenAPI security requirements:
/// - ApiKey for /v1/*
/// - Bearer JWT for admin surfaces
/// - none for public health/auth/metrics/swagger
/// </summary>
public sealed class GatewaySwaggerAuthOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var relative = context.ApiDescription.RelativePath ?? string.Empty;
        var pathString = new PathString("/" + StripRouteParams(relative).TrimStart('/'));

        operation.Security ??= new List<OpenApiSecurityRequirement>();
        operation.Security.Clear();

        if (GatewayAuthPaths.IsAnonymousPublic(pathString))
            return;

        if (GatewayAuthPaths.IsAdminJwtSurface(pathString) || HasAdminAuthorize(context))
        {
            operation.Security.Add(CreateRequirement("Bearer"));
            return;
        }

        if (GatewayAuthPaths.IsInferenceApi(pathString))
        {
            operation.Security.Add(CreateRequirement("ApiKey"));
        }
    }

    private static OpenApiSecurityRequirement CreateRequirement(string schemeId) =>
        new()
        {
            [new OpenApiSecuritySchemeReference(schemeId)] = new List<string>()
        };

    private static bool HasAdminAuthorize(OperationFilterContext context)
    {
        IEnumerable<object> typeAttrs =
            context.MethodInfo.DeclaringType?.GetCustomAttributes(true)
            ?? Enumerable.Empty<object>();

        var attrs = context.MethodInfo
            .GetCustomAttributes(true)
            .Concat(typeAttrs);

        return attrs.OfType<AuthorizeAttribute>()
            .Any(a => string.Equals(
                a.Roles,
                SecurityOptions.AdminRole,
                StringComparison.OrdinalIgnoreCase));
    }

    private static string StripRouteParams(string path)
    {
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var kept = parts.Where(p => !(p.StartsWith('{') && p.EndsWith('}'))).ToArray();
        return string.Join('/', kept);
    }
}
