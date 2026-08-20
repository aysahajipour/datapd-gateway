using DataPdAI.Gateway.Services;

namespace DataPdAI.Gateway.Tests;

public sealed class NodeManagerUrlTests
{
    [Theory]
    [InlineData("http://localhost:8000", true)]
    [InlineData("https://vllm.example.com", true)]
    [InlineData("file:///etc/passwd", false)]
    [InlineData("ftp://example.com", false)]
    [InlineData("not-a-url", false)]
    [InlineData("", false)]
    [InlineData("http://user:pass@host/", false)]
    public void IsSafeNodeBaseUrl_ValidatesScheme(string url, bool expected)
    {
        Assert.Equal(expected, NodeManager.IsSafeNodeBaseUrl(url));
    }
}
