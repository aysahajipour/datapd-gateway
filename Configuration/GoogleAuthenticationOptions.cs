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

    /// <summary>
    /// Optional Google Workspace `hd` allowlist. Empty allows any verified Google account.
    /// </summary>
    public string[] AllowedHostedDomains { get; set; } = Array.Empty<string>();

    public bool IsAvailable =>
        Enabled &&
        !string.IsNullOrWhiteSpace(ClientId) &&
        !string.IsNullOrWhiteSpace(ClientSecret);

    /// <summary>
    /// The Google Identity Services idToken flow only needs the client id — the browser
    /// performs the authorization, so no client secret is involved.
    /// </summary>
    public bool IsIdTokenAvailable =>
        Enabled &&
        !string.IsNullOrWhiteSpace(ClientId);

    public string ResolvedCallbackPath =>
        string.IsNullOrWhiteSpace(CallbackPath)
            ? "/api/auth/google/callback"
            : CallbackPath.Trim();
}
