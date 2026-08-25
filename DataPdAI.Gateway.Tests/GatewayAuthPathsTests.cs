using DataPdAI.Gateway.Models;
using DataPdAI.Gateway.Security;
using Microsoft.AspNetCore.Http;

namespace DataPdAI.Gateway.Tests;

public sealed class GatewayAuthPathsTests
{
    [Theory]
    [InlineData("/health")]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    [InlineData("/metrics")]
    [InlineData("/api/auth/login")]
    [InlineData("/api/admin/api-keys")]
    [InlineData("/api/nodes")]
    [InlineData("/api/load-balancer/nodes")]
    [InlineData("/admin/metrics")]
    [InlineData("/admin/usage")]
    [InlineData("/swagger/index.html")]
    public void AdminAndPublicPaths_SkipApiKey(string path)
    {
        Assert.True(GatewayAuthPaths.SkipsApiKeyAuthentication(new PathString(path)));
    }

    [Theory]
    [InlineData("/v1/models")]
    [InlineData("/v1/chat/completions")]
    [InlineData("/v1/embeddings")]
    public void InferencePaths_RequireApiKey(string path)
    {
        Assert.False(GatewayAuthPaths.SkipsApiKeyAuthentication(new PathString(path)));
        Assert.True(GatewayAuthPaths.IsInferenceApi(new PathString(path)));
    }

    [Fact]
    public void AdminSurfaces_AreJwtNotApiKey()
    {
        Assert.True(GatewayAuthPaths.IsAdminJwtSurface(new PathString("/api/nodes")));
        Assert.True(GatewayAuthPaths.IsAdminJwtSurface(new PathString("/api/admin/usage/summary")));
        Assert.False(GatewayAuthPaths.IsInferenceApi(new PathString("/api/admin")));
    }
}

public sealed class RateLimitBucketKeyTests
{
    [Fact]
    public void UsesApiClientId_WhenPresent()
    {
        var context = new DefaultHttpContext();
        var id = Guid.Parse("11111111-1111-1111-1111-111111111111");
        context.Items["ApiClient"] = new ApiKey
        {
            Id = id,
            Name = "test",
            Key = "unused",
            Enabled = true
        };

        Assert.Equal("key:11111111111111111111111111111111", RateLimitBucketKey.Resolve(context));
    }

    [Fact]
    public void FallsBackToIp_WhenNoClient()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("203.0.113.10");

        Assert.Equal("ip:203.0.113.10", RateLimitBucketKey.Resolve(context));
    }

    [Fact]
    public void DoesNotUseLegacyApiKeyItem()
    {
        var context = new DefaultHttpContext();
        context.Items["ApiKey"] = "sk_live_should_not_matter";
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Loopback;

        Assert.Equal("ip:127.0.0.1", RateLimitBucketKey.Resolve(context));
    }
}
