using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Services;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Tests;

public sealed class RateLimiterTests
{
    [Fact]
    public void AllowsRequests_UntilPerMinuteLimit()
    {
        var limiter = Create(requestsPerMinute: 3, maxConcurrent: 10);

        Assert.True(limiter.CheckRequest("k").Allowed);
        Assert.True(limiter.CheckRequest("k").Allowed);
        Assert.True(limiter.CheckRequest("k").Allowed);
        var blocked = limiter.CheckRequest("k");

        Assert.False(blocked.Allowed);
        Assert.True(blocked.RetryAfterSeconds >= 1);
    }

    [Fact]
    public void RejectsWhenConcurrentLimitExceeded()
    {
        var limiter = Create(requestsPerMinute: 60, maxConcurrent: 2);

        Assert.True(limiter.CheckRequest("k").Allowed);
        Assert.True(limiter.CheckRequest("k").Allowed);
        Assert.False(limiter.CheckRequest("k").Allowed);
    }

    [Fact]
    public void Disabled_AlwaysAllows()
    {
        var limiter = Create(requestsPerMinute: 1, maxConcurrent: 1, enabled: false);

        Assert.True(limiter.CheckRequest("k").Allowed);
        Assert.True(limiter.CheckRequest("k").Allowed);
    }

    private static RateLimiterService Create(
        int requestsPerMinute,
        int maxConcurrent,
        bool enabled = true)
    {
        return new RateLimiterService(Options.Create(new RateLimitOptions
        {
            Enabled = enabled,
            RequestsPerMinute = requestsPerMinute,
            MaxConcurrentRequests = maxConcurrent
        }));
    }
}
