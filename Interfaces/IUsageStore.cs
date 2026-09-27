using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface IUsageStore
{
    Task AddAsync(
        UsageRecord record,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UsageRecord>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UsageRecord>> GetByApiKeyAsync(
        string apiKey,
        CancellationToken cancellationToken = default);

    Task ClearAsync(
        CancellationToken cancellationToken = default);

    Task<int> CountAsync(
        CancellationToken cancellationToken = default);

    Task<long> SumTotalTokensAsync(
        CancellationToken cancellationToken = default);

    Task<double> AverageLatencyMsAsync(
        CancellationToken cancellationToken = default);

    Task<int> CountByStatusAsync(
        bool successful,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UsageRecord>> GetRecentAsync(
        int limit,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UsageAggregateByModel>> GetAggregatesByModelAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UsageAggregateByNode>> GetAggregatesByNodeAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UsageAggregateByDay>> GetDailyAggregatesAsync(
        CancellationToken cancellationToken = default);
}

public sealed class UsageAggregateByModel
{
    public string Model { get; init; } = string.Empty;
    public int Requests { get; init; }
    public long TotalTokens { get; init; }
    public double AverageLatencyMs { get; init; }
}

public sealed class UsageAggregateByNode
{
    public string Node { get; init; } = string.Empty;
    public int Requests { get; init; }
    public int Successful { get; init; }
    public int Failed { get; init; }
    public double AverageLatencyMs { get; init; }
}

public sealed class UsageAggregateByDay
{
    public DateTime Date { get; init; }
    public int Requests { get; init; }
    public long Tokens { get; init; }
}
