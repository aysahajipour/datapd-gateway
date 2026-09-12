using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface IUsageAnalyticsService
{
    Task<object> GetSummaryAsync(
        CancellationToken cancellationToken = default);


    Task<IReadOnlyList<UsageRecord>> GetRecentAsync(
        int limit,
        CancellationToken cancellationToken = default);



    Task<object> GetByModelAsync(
        CancellationToken cancellationToken = default);



    Task<object> GetByNodeAsync(
        CancellationToken cancellationToken = default);



    Task<object> GetDailyUsageAsync(
        CancellationToken cancellationToken = default);
}
