using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface IUsageAnalyticsService
{
    Task<UsageStatistics> GetStatisticsAsync(
        CancellationToken cancellationToken = default);
}