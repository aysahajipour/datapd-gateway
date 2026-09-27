namespace DataPdAI.Gateway.Interfaces;

public sealed record GoogleIdentity
{
    public required string Subject { get; init; }

    public required string Email { get; init; }

    public required bool EmailVerified { get; init; }

    public string? Name { get; init; }

    /// <summary>Google Workspace `hd` claim, when present.</summary>
    public string? HostedDomain { get; init; }
}

public sealed class GoogleSignInResult
{
    public bool Success { get; init; }

    public int StatusCode { get; init; } = 200;

    public string? Token { get; init; }

    public string? Error { get; init; }

    /// <summary>
    /// True when the account exists but has no verified phone. No access token is issued in
    /// that case — the caller must finish OTP verification with <see cref="LinkToken"/>.
    /// </summary>
    public bool NeedsPhoneLink { get; init; }

    /// <summary>Plaintext single-use phone-link ticket. Only set when <see cref="NeedsPhoneLink"/>.</summary>
    public string? LinkToken { get; init; }

    public static GoogleSignInResult Ok(string token) =>
        new() { Success = true, StatusCode = 200, Token = token };

    public static GoogleSignInResult PhoneLinkRequired(string linkToken) =>
        new()
        {
            Success = true,
            StatusCode = 200,
            NeedsPhoneLink = true,
            LinkToken = linkToken
        };

    public static GoogleSignInResult Fail(string error, int statusCode) =>
        new() { Success = false, StatusCode = statusCode, Error = error };
}

public interface IGoogleAuthService
{
    Task<GoogleSignInResult> SignInAsync(
        GoogleIdentity identity,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Google Identity Services flow: validates a browser-issued idToken, then applies the same
    /// account resolution and phone-link gate as the redirect callback.
    /// </summary>
    Task<GoogleSignInResult> SignInWithIdTokenAsync(
        string idToken,
        CancellationToken cancellationToken = default);
}
