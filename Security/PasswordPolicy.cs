using DataPdAI.Gateway.Exceptions;

namespace DataPdAI.Gateway.Security;

public static class PasswordPolicy
{
    public const int MinLength = 8;
    public const int MaxLength = 128;

    public static void ValidatePassword(string? password)
    {
        if (string.IsNullOrWhiteSpace(password))
            throw new InvalidAuthRequestException("Password is required.");

        if (password.Length < MinLength || password.Length > MaxLength)
            throw new InvalidAuthRequestException("Password must be 8 to 128 characters.");

        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            throw new InvalidAuthRequestException("Password must contain letters and digits.");
    }

    public static void ValidateConfirmation(string? password, string? confirmation)
    {
        if (string.IsNullOrWhiteSpace(confirmation) ||
            !string.Equals(password, confirmation, StringComparison.Ordinal))
        {
            throw new InvalidAuthRequestException("Password confirmation does not match.");
        }
    }
}
