using System.Security.Cryptography;
using System.Text;

namespace DataPdAI.Gateway.Services;

public static class ApiKeyHasher
{
    public static string Hash(string plaintext)
    {
        if (string.IsNullOrWhiteSpace(plaintext))
            throw new ArgumentException("API key is required.", nameof(plaintext));

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(plaintext));
        return Convert.ToHexString(bytes);
    }

    public static string GeneratePlaintext()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        return "sk_live_" + Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static string Mask(string? key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length < 10)
            return "***";

        return $"{key[..5]}****{key[^4..]}";
    }
}
