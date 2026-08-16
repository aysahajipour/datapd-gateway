using System.Security.Cryptography;
using System.Text;

namespace DataPdAI.Gateway.Services;

public static class ApiKeyHasher
{
    public static string ComputeHash(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes);
    }
}
