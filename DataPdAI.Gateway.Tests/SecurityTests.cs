using DataPdAI.Gateway.Configuration;

namespace DataPdAI.Gateway.Tests;

public sealed class GoogleAuthHttpResponseSecurityTests
{
    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///etc/passwd")]
    [InlineData("/relative")]
    [InlineData("https://evil.example#existing")]
    [InlineData("https://user:pass@evil.example")]
    public void RejectsUnsafeFrontendRedirects(string url)
    {
        Assert.False(Services.GoogleAuthHttpResponse.TryCreateSafeFrontendRedirect(
            url,
            "abc.def.ghi",
            out _));
    }
}

public sealed class GoogleAuthenticationOptionsTests
{
    [Fact]
    public void IsAvailable_RequiresEnabledAndCredentials()
    {
        Assert.False(new GoogleAuthenticationOptions { Enabled = true }.IsAvailable);
        Assert.False(new GoogleAuthenticationOptions
        {
            Enabled = false,
            ClientId = "id",
            ClientSecret = "secret"
        }.IsAvailable);
        Assert.True(new GoogleAuthenticationOptions
        {
            Enabled = true,
            ClientId = "id",
            ClientSecret = "secret"
        }.IsAvailable);
    }
}
