using System.Security.Cryptography;
using System.Text;

namespace DataPdAI.Gateway.Security;

public static class OtpHashing
{
    public static string CreateNumericOtp(int length)
    {
        if (length is < 4 or > 10)
            length = 6;

        Span<byte> bytes = stackalloc byte[length];
        RandomNumberGenerator.Fill(bytes);

        var chars = new char[length];
        for (var i = 0; i < length; i++)
            chars[i] = (char)('0' + (bytes[i] % 10));

        return new string(chars);
    }

    public static string Sha256Hex(string value)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(hash);
    }

    public static bool FixedTimeEqualsHex(string a, string b)
    {
        var left = Encoding.UTF8.GetBytes(a.Trim().ToUpperInvariant());
        var right = Encoding.UTF8.GetBytes(b.Trim().ToUpperInvariant());
        return CryptographicOperations.FixedTimeEquals(left, right);
    }
}
