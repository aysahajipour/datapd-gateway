using System.Collections.Concurrent;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;

public sealed class RateLimiterService : IRateLimiter
{
    private readonly RateLimitOptions _options;

    private readonly ConcurrentDictionary<string, Queue<DateTime>>
        _requests = new();

    private readonly ConcurrentDictionary<string, int>
        _activeRequests = new();

    private DateTime _lastCleanupUtc = DateTime.UtcNow;

    private static readonly TimeSpan CleanupInterval =
        TimeSpan.FromMinutes(1);

    private static readonly TimeSpan IdleKeyTtl =
        TimeSpan.FromMinutes(2);

    public RateLimiterService(
        IOptions<RateLimitOptions> options)
    {
        _options = options.Value;
    }

    public RateLimitResult CheckRequest(
        string apiKey)
    {
        if (!_options.Enabled)
        {
            return new RateLimitResult
            {
                Allowed = true,
                Limit = _options.RequestsPerMinute,
                Remaining = _options.RequestsPerMinute,
                RetryAfterSeconds = 0
            };
        }

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            apiKey = "anonymous";
        }

        CleanupStaleKeysIfNeeded();

        var now = DateTime.UtcNow;

        var queue =
            _requests.GetOrAdd(
                apiKey,
                _ => new Queue<DateTime>());

        lock (queue)
        {
            var windowStart =
                now.AddMinutes(-1);

            while (queue.Count > 0 &&
                  queue.Peek() < windowStart)
            {
                queue.Dequeue();
            }

            var remaining =
                Math.Max(
                    0,
                    _options.RequestsPerMinute - queue.Count);

            if (queue.Count >= _options.RequestsPerMinute)
            {
                var retryAfter =
                    (int)Math.Ceiling(
                        (queue.Peek()
                        .AddMinutes(1)
                        - now)
                        .TotalSeconds);

                return new RateLimitResult
                {
                    Allowed = false,
                    Limit = _options.RequestsPerMinute,
                    Remaining = 0,
                    RetryAfterSeconds =
                        Math.Max(retryAfter, 1)
                };
            }

            queue.Enqueue(now);

            var active =
                _activeRequests.AddOrUpdate(
                    apiKey,
                    1,
                    (_, current) => current + 1);

            if (active >
               _options.MaxConcurrentRequests)
            {
                ReleaseRequest(apiKey);

                return new RateLimitResult
                {
                    Allowed = false,
                    Limit = _options.RequestsPerMinute,
                    Remaining = remaining,
                    RetryAfterSeconds = 1
                };
            }

            return new RateLimitResult
            {
                Allowed = true,
                Limit = _options.RequestsPerMinute,
                Remaining = remaining - 1,
                RetryAfterSeconds = 0
            };
        }
    }

    public void ReleaseRequest(
        string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            apiKey = "anonymous";
        }

        if (!_activeRequests.TryGetValue(
            apiKey,
            out var current))
        {
            return;
        }

        if (current <= 1)
        {
            _activeRequests.TryRemove(
                apiKey,
                out _);

            return;
        }

        _activeRequests.AddOrUpdate(
            apiKey,
            0,
            (_, value) =>
                Math.Max(
                    0,
                    value - 1));
    }

    private void CleanupStaleKeysIfNeeded()
    {
        var now = DateTime.UtcNow;

        if (now - _lastCleanupUtc < CleanupInterval)
        {
            return;
        }

        _lastCleanupUtc = now;

        var cutoff = now - IdleKeyTtl;

        foreach (var pair in _requests)
        {
            var queue = pair.Value;

            lock (queue)
            {
                while (queue.Count > 0 &&
                       queue.Peek() < cutoff)
                {
                    queue.Dequeue();
                }

                if (queue.Count == 0)
                {
                    var hasActive =
                        _activeRequests.TryGetValue(
                            pair.Key,
                            out var active) &&
                        active > 0;

                    if (!hasActive)
                    {
                        _requests.TryRemove(pair.Key, out _);
                        _activeRequests.TryRemove(pair.Key, out _);
                    }
                }
            }
        }
    }
}
