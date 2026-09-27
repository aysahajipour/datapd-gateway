using System.Collections.Concurrent;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

public sealed class MemoryUsageStore : IUsageStore
{
    private readonly ConcurrentBag<UsageRecord> _records = new();

    public Task AddAsync(
        UsageRecord record,
        CancellationToken cancellationToken = default)
    {
        _records.Add(record);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<UsageRecord>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<UsageRecord>>(
            _records
                .OrderByDescending(x => x.Timestamp)
                .ToList());
    }

    public Task<IReadOnlyList<UsageRecord>> GetByApiKeyAsync(
        string apiKey,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<UsageRecord>>(
            _records
                .Where(x => x.ApiKey == apiKey)
                .OrderByDescending(x => x.Timestamp)
                .ToList());
    }

    public Task ClearAsync(
        CancellationToken cancellationToken = default)
    {
        while (_records.TryTake(out _))
        {
        }

        return Task.CompletedTask;
    }

    public Task<int> CountAsync(
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_records.Count);
    }

    public Task<long> SumTotalTokensAsync(
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(
            _records.Sum(x => (long)x.TotalTokens));
    }

    public Task<double> AverageLatencyMsAsync(
        CancellationToken cancellationToken = default)
    {
        if (_records.IsEmpty)
        {
            return Task.FromResult(0d);
        }

        return Task.FromResult(
            _records.Average(x => x.LatencyMs));
    }

    public Task<int> CountByStatusAsync(
        bool successful,
        CancellationToken cancellationToken = default)
    {
        var count = successful
            ? _records.Count(x => x.StatusCode == 200)
            : _records.Count(x => x.StatusCode != 200);

        return Task.FromResult(count);
    }

    public Task<IReadOnlyList<UsageRecord>> GetRecentAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        if (limit <= 0)
        {
            return Task.FromResult<IReadOnlyList<UsageRecord>>(
                Array.Empty<UsageRecord>());
        }

        return Task.FromResult<IReadOnlyList<UsageRecord>>(
            _records
                .OrderByDescending(x => x.Timestamp)
                .Take(limit)
                .ToList());
    }

    public Task<IReadOnlyList<UsageAggregateByModel>> GetAggregatesByModelAsync(
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<UsageAggregateByModel> result =
            _records
                .GroupBy(x => x.Model)
                .Select(x => new UsageAggregateByModel
                {
                    Model = x.Key,
                    Requests = x.Count(),
                    TotalTokens = x.Sum(r => (long)r.TotalTokens),
                    AverageLatencyMs = x.Average(r => r.LatencyMs)
                })
                .OrderByDescending(x => x.Requests)
                .ToList();

        return Task.FromResult(result);
    }

    public Task<IReadOnlyList<UsageAggregateByNode>> GetAggregatesByNodeAsync(
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<UsageAggregateByNode> result =
            _records
                .GroupBy(x => x.Node)
                .Select(x => new UsageAggregateByNode
                {
                    Node = x.Key,
                    Requests = x.Count(),
                    Successful = x.Count(r => r.StatusCode == 200),
                    Failed = x.Count(r => r.StatusCode != 200),
                    AverageLatencyMs = x.Average(r => r.LatencyMs)
                })
                .ToList();

        return Task.FromResult(result);
    }

    public Task<IReadOnlyList<UsageAggregateByDay>> GetDailyAggregatesAsync(
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<UsageAggregateByDay> result =
            _records
                .GroupBy(x => x.Timestamp.Date)
                .Select(x => new UsageAggregateByDay
                {
                    Date = x.Key,
                    Requests = x.Count(),
                    Tokens = x.Sum(r => (long)r.TotalTokens)
                })
                .OrderBy(x => x.Date)
                .ToList();

        return Task.FromResult(result);
    }
}
