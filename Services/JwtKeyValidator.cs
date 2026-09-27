using System.Text;
using DataPdAI.Gateway.Configuration;

namespace DataPdAI.Gateway.Services;

public static class JwtKeyValidator
{
    public static string Validate(string? key, bool isDevelopment)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException("Jwt:Key is missing or empty.");

        var byteLength = Encoding.UTF8.GetByteCount(key);
        if (byteLength < SecurityOptions.MinimumJwtKeyBytes)
        {
            throw new InvalidOperationException(
                $"Jwt:Key must be at least {SecurityOptions.MinimumJwtKeyBytes} UTF-8 bytes.");
        }

        if (!isDevelopment && LooksLikePlaceholder(key))
        {
            throw new InvalidOperationException(
                "Jwt:Key must be a non-placeholder signing key in non-Development environments.");
        }

        return key;
    }

    public static bool LooksLikePlaceholder(string key) =>
        key.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("YOUR_", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("DEV_ONLY", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("PLACEHOLDER", StringComparison.OrdinalIgnoreCase);
}
