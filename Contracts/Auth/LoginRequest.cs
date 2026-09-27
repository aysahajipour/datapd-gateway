namespace DataPdAI.Gateway.Contracts.Auth;

public sealed class LoginRequest
{
    public string? Phone { get; set; }

    /// <summary>Alias for <see cref="Phone"/>.</summary>
    public string? PhoneNumber { get; set; }

    /// <summary>Legacy identifier for pre-phone accounts (email or mobile digits).</summary>
    public string? Username { get; set; }

    /// <summary>Legacy identifier for pre-phone accounts.</summary>
    public string? Email { get; set; }

    public string Password { get; set; } = string.Empty;

    public string? ResolvedPhone =>
        FirstNonEmpty(Phone, PhoneNumber);

    public string? ResolvedLegacyIdentifier =>
        FirstNonEmpty(Email, Username);

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
}
