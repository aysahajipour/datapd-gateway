namespace DataPdAI.Gateway.Contracts.Auth;

public sealed class RegisterRequest
{
    /// <summary>Preferred display name field.</summary>
    public string? DisplayName { get; set; }

    /// <summary>Frontend alias for <see cref="DisplayName"/>.</summary>
    public string? Username { get; set; }

    /// <summary>Legacy Gateway alias for <see cref="DisplayName"/>.</summary>
    public string? Name { get; set; }

    /// <summary>Optional — phone-first registration does not require an email.</summary>
    public string? Email { get; set; }

    public string? PhoneNumber { get; set; }

    /// <summary>Alias for <see cref="PhoneNumber"/>.</summary>
    public string? Phone { get; set; }

    public string Password { get; set; } = string.Empty;

    public string? ConfirmPassword { get; set; }

    public string? Otp { get; set; }

    /// <summary>Alias for <see cref="Otp"/>.</summary>
    public string? Code { get; set; }

    public string? ResolvedDisplayName =>
        FirstNonEmpty(DisplayName, Username, Name);

    public string? ResolvedPhone =>
        FirstNonEmpty(PhoneNumber, Phone);

    public string? ResolvedOtp =>
        FirstNonEmpty(Otp, Code);

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
}
