using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

public sealed class UsageAnalyticsService : IUsageAnalyticsService
{
    private readonly IUsageStore _usageStore;

    public UsageAnalyticsService(
        IUsageStore usageStore)
    {
        _usageStore = usageStore;
    }


    public async Task<UsageStatistics> GetStatisticsAsync(
        CancellationToken cancellationToken = default)
    {
        var records =
            await _usageStore.GetAllAsync(
                cancellationToken);


        var totalRequests =
            records.Count;


        var successfulRequests =
            records.Count(x =>
                x.StatusCode >= 200 &&
                x.StatusCode < 300);


        var failedRequests =
            totalRequests - successfulRequests;


        var totalPromptTokens =
            records.Sum(x =>
                x.PromptTokens);


        var totalCompletionTokens =
            records.Sum(x =>
                x.CompletionTokens);


        var totalTokens =
            records.Sum(x =>
                x.TotalTokens);


        var averageLatency =
            records.Count == 0
                ? 0
                : records.Average(x =>
                    x.LatencyMs);



        var models =
            records
                .GroupBy(x => x.Model)
                .Select(x => new ModelUsageStatistics
                {
                    Name = x.Key,
                    Requests = x.Count()
                })
                .OrderByDescending(x =>
                    x.Requests)
                .ToList();



        var nodes =
            records
                .GroupBy(x => x.Node)
                .Select(x => new NodeUsageStatistics
                {
                    Name = x.Key,
                    Requests = x.Count()
                })
                .OrderByDescending(x =>
                    x.Requests)
                .ToList();



        return new UsageStatistics
        {
            TotalRequests = totalRequests,

            SuccessfulRequests =
                successfulRequests,

            FailedRequests =
                failedRequests,

            TotalPromptTokens =
                totalPromptTokens,

            TotalCompletionTokens =
                totalCompletionTokens,

            TotalTokens =
                totalTokens,

            AverageLatencyMs =
                averageLatency,

            Models = models,

            Nodes = nodes
        };
    }
}