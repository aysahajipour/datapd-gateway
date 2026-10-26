namespace DataPdAI.Gateway.Security;

/// <summary>
/// Central path rules for authentication middleware.
/// Inference (/v1/*) requires a Gateway API key.
/// Admin surfaces require JWT Admin (ASP.NET [Authorize]) and skip API-key middleware
/// so Bearer JWTs are not misinterpreted as sk_live_ keys.
/// </summary>
public static class GatewayAuthPaths
{
    /// <summary>
    /// Paths that must not require a Gateway API key.
    /// JWT / anonymous rules still apply via ASP.NET auth where configured.
    /// </summary>
    public static bool SkipsApiKeyAuthentication(PathString path)
    {
        return path.Equals("/api/telemetry/features", StringComparison.OrdinalIgnoreCase)
               || path.Equals("/api/math/calculate", StringComparison.OrdinalIgnoreCase)
               || path.StartsWithSegments("/swagger")
               || path.StartsWithSegments("/health")
               || path.StartsWithSegments("/metrics")
               || path.StartsWithSegments("/api/auth")
               || path.StartsWithSegments("/api/billing")
               || path.StartsWithSegments("/api/me")
               // Admin JWT surfaces (Authorize Admin on controllers)
               || path.StartsWithSegments("/api/admin")
               || path.StartsWithSegments("/api/nodes")
               || path.StartsWithSegments("/api/load-balancer")
               || path.StartsWithSegments("/admin/metrics")
               || path.StartsWithSegments("/admin/usage");
    }

    public static bool IsInferenceApi(PathString path) =>
        path.StartsWithSegments("/v1");

    public static bool IsAdminJwtSurface(PathString path) =>
        path.StartsWithSegments("/api/admin")
        || path.StartsWithSegments("/api/nodes")
        || path.StartsWithSegments("/api/load-balancer")
        || path.StartsWithSegments("/admin/metrics")
        || path.StartsWithSegments("/admin/usage");

    /// <summary>
    /// Per-request session checks from the Platform. JWT-protected, so it is kept out of the
    /// shared anonymous rate-limit bucket; otherwise normal chat traffic would starve sign-in.
    /// </summary>
    public static bool IsSessionIntrospection(PathString path) =>
        path.Equals("/api/auth/session", StringComparison.OrdinalIgnoreCase);

    public static bool IsAnonymousPublic(PathString path) =>
        path.StartsWithSegments("/health")
        || path.StartsWithSegments("/swagger")
        || path.StartsWithSegments("/metrics")
        || path.StartsWithSegments("/api/auth");
}

