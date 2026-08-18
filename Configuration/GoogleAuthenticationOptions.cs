namespace DataPdAI.Gateway.Configuration;

public sealed class GoogleAuthenticationOptions
{
    public const string SectionName = "GoogleAuthentication";

    public const string AuthenticationScheme = "Google";

    public const string ExternalScheme = "GoogleExternal";

    public bool Enabled { get; set; }

    public string ClientId { get; set; } = string.Empty;

    public string ClientSecret { get; set; } = string.Empty;

    public string CallbackPath { get; set; } = "/api/auth/google/callback";

    public string FrontendRedirectUrl { get; set; } = string.Empty;

    public bool IsAvailable =>
        Enabled &&
        !string.IsNullOrWhiteSpace(ClientId) &&
        !string.IsNullOrWhiteSpace(ClientSecret);

    public string ResolvedCallbackPath =>
        string.IsNullOrWhiteSpace(CallbackPath)
            ? "/api/auth/google/callback"
            : CallbackPath.Trim();
}
