namespace DataPdAI.Gateway.Services;

public static class OtpPurposes
{
    public const string PhoneVerification = "PhoneVerification";
    public const string PasswordReset = "PasswordReset";
    public const string LoginVerification = "LoginVerification";
    public const string Registration = "Registration";
    public const string LinkPhone = "LinkPhone";

    public static bool IsValid(string? purpose) =>
        Normalize(purpose) is not null;

    /// <summary>
    /// Maps public aliases (register, reset, link-phone) to canonical purpose names.
    /// </summary>
    public static string? Normalize(string? purpose)
    {
        if (string.IsNullOrWhiteSpace(purpose))
            return null;

        var trimmed = purpose.Trim();
        if (string.Equals(trimmed, PhoneVerification, StringComparison.OrdinalIgnoreCase))
            return PhoneVerification;
        if (string.Equals(trimmed, PasswordReset, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "reset", StringComparison.OrdinalIgnoreCase))
            return PasswordReset;
        if (string.Equals(trimmed, LoginVerification, StringComparison.OrdinalIgnoreCase))
            return LoginVerification;
        if (string.Equals(trimmed, Registration, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "register", StringComparison.OrdinalIgnoreCase))
            return Registration;
        if (string.Equals(trimmed, LinkPhone, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "link-phone", StringComparison.OrdinalIgnoreCase))
            return LinkPhone;

        return null;
    }
}
