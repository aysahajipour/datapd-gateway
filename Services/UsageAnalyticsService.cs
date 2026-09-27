using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

public sealed class UsageAnalyticsService
    : IUsageAnalyticsService
{
    private readonly IUsageStore _usageStore;

    public UsageAnalyticsService(
        IUsageStore usageStore)
    {
        _usageStore = usageStore;
    }

    public async Task<object> GetSummaryAsync(
        CancellationToken cancellationToken = default)
    {
        var totalRequests =
            await _usageStore.CountAsync(cancellationToken);

        var successful =
            await _usageStore.CountByStatusAsync(
                successful: true,
                cancellationToken);

        var failed =
            await _usageStore.CountByStatusAsync(
                successful: false,
                cancellationToken);

        var totalTokens =
            await _usageStore.SumTotalTokensAsync(
                cancellationToken);

        var averageLatency =
            await _usageStore.AverageLatencyMsAsync(
                cancellationToken);

        return new
        {
            TotalRequests = totalRequests,
            SuccessfulRequests = successful,
            FailedRequests = failed,
            TotalTokens = totalTokens,
            AverageLatencyMs = averageLatency
        };
    }

    public Task<IReadOnlyList<UsageRecord>> GetRecentAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        return _usageStore.GetRecentAsync(
            limit,
            cancellationToken);
    }

    public async Task<object> GetByModelAsync(
        CancellationToken cancellationToken = default)
    {
        var aggregates =
            await _usageStore.GetAggregatesByModelAsync(
                cancellationToken);

        return aggregates
            .Select(x => new
            {
                x.Model,
                x.Requests,
                x.TotalTokens,
                x.AverageLatencyMs
            })
            .ToList();
    }

    public async Task<object> GetByNodeAsync(
        CancellationToken cancellationToken = default)
    {
        var aggregates =
            await _usageStore.GetAggregatesByNodeAsync(
                cancellationToken);

        return aggregates
            .Select(x => new
            {
                x.Node,
                x.Requests,
                x.Successful,
                x.Failed,
                x.AverageLatencyMs
            })
            .ToList();
    }

    public async Task<object> GetDailyUsageAsync(
        CancellationToken cancellationToken = default)
    {
        var aggregates =
            await _usageStore.GetDailyAggregatesAsync(
                cancellationToken);

        return aggregates
            .Select(x => new
            {
                x.Date,
                x.Requests,
                x.Tokens
            })
            .ToList();
    }
}
