using System.Collections.Concurrent;
using System.Reflection;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Services;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Tests;

public sealed class RateLimiterServiceTests
{
    private static RateLimiterService Create(int requestsPerMinute = 3, int maxConcurrent = 10)
    {
        return new RateLimiterService(Options.Create(new RateLimitOptions
        {
            Enabled = true,
            RequestsPerMinute = requestsPerMinute,
            MaxConcurrentRequests = maxConcurrent
        }));
    }

    [Fact]
    public void CheckRequest_AllowsUnderLimit()
    {
        var limiter = Create(requestsPerMinute: 3);

        var first = limiter.CheckRequest("key-1");
        var second = limiter.CheckRequest("key-1");

        Assert.True(first.Allowed);
        Assert.True(second.Allowed);
        Assert.Equal(3, first.Limit);
        Assert.Equal(2, first.Remaining);
        Assert.Equal(1, second.Remaining);

        limiter.ReleaseRequest("key-1");
        limiter.ReleaseRequest("key-1");
    }

    [Fact]
    public void CheckRequest_BlocksOverLimit()
    {
        var limiter = Create(requestsPerMinute: 2);

        Assert.True(limiter.CheckRequest("key-2").Allowed);
        Assert.True(limiter.CheckRequest("key-2").Allowed);

        var blocked = limiter.CheckRequest("key-2");
        Assert.False(blocked.Allowed);
        Assert.Equal(0, blocked.Remaining);
        Assert.True(blocked.RetryAfterSeconds >= 1);

        limiter.ReleaseRequest("key-2");
        limiter.ReleaseRequest("key-2");
    }

    [Fact]
    public void WhenDisabled_AlwaysAllows()
    {
        var limiter = new RateLimiterService(Options.Create(new RateLimitOptions
        {
            Enabled = false,
            RequestsPerMinute = 1,
            MaxConcurrentRequests = 1
        }));

        Assert.True(limiter.CheckRequest("any").Allowed);
        Assert.True(limiter.CheckRequest("any").Allowed);
    }

    [Fact]
    public void Cleanup_RemovesIdleKeys()
    {
        var limiter = Create(requestsPerMinute: 5);
        Assert.True(limiter.CheckRequest("idle-key").Allowed);
        limiter.ReleaseRequest("idle-key");

        var requestsField = typeof(RateLimiterService)
            .GetField("_requests", BindingFlags.Instance | BindingFlags.NonPublic);
        var lastCleanupField = typeof(RateLimiterService)
            .GetField("_lastCleanupUtc", BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.NotNull(requestsField);
        Assert.NotNull(lastCleanupField);

        var requests = (ConcurrentDictionary<string, Queue<DateTime>>)requestsField!.GetValue(limiter)!;
        Assert.True(requests.ContainsKey("idle-key"));

        lock (requests["idle-key"])
        {
            requests["idle-key"].Clear();
            requests["idle-key"].Enqueue(DateTime.UtcNow.AddMinutes(-5));
        }

        lastCleanupField!.SetValue(limiter, DateTime.UtcNow.AddMinutes(-2));

        // Trigger cleanup path
        Assert.True(limiter.CheckRequest("other-key").Allowed);
        limiter.ReleaseRequest("other-key");

        Assert.False(requests.ContainsKey("idle-key"));
    }
}
