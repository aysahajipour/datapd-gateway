namespace DataPdAI.Gateway.Interfaces;

public sealed record GoogleIdentity
{
    public required string Subject { get; init; }

    public required string Email { get; init; }

    public required bool EmailVerified { get; init; }

    public string? Name { get; init; }
}

public sealed class GoogleSignInResult
{
    public bool Success { get; init; }

    public int StatusCode { get; init; } = 200;

    public string? Token { get; init; }

    public string? Error { get; init; }

    public static GoogleSignInResult Ok(string token) =>
        new() { Success = true, StatusCode = 200, Token = token };

    public static GoogleSignInResult Fail(string error, int statusCode) =>
        new() { Success = false, StatusCode = statusCode, Error = error };
}

public interface IGoogleAuthService
{
    Task<GoogleSignInResult> SignInAsync(
        GoogleIdentity identity,
        CancellationToken cancellationToken = default);
}
