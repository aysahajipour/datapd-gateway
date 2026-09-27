using System.Security.Cryptography;
using System.Text;
using DataPdAI.Gateway.Services;

namespace DataPdAI.Gateway.Tests;

public sealed class ApiKeyHasherTests
{
    [Fact]
    public void ComputeHash_IsDeterministic_AndMatchesSha256Hex()
    {
        const string key = "sk_live_test_key_value";

        var first = ApiKeyHasher.ComputeHash(key);
        var second = ApiKeyHasher.ComputeHash(key);

        Assert.Equal(first, second);

        var expected = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
        Assert.Equal(expected, first);
        Assert.Equal(64, first.Length);
    }

    [Fact]
    public void ComputeHash_DiffersForDifferentInputs()
    {
        var a = ApiKeyHasher.ComputeHash("key-a");
        var b = ApiKeyHasher.ComputeHash("key-b");
        Assert.NotEqual(a, b);
    }
}
