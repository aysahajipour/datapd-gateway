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

        var records =
            await _usageStore.GetAllAsync(
                cancellationToken);


        return new
        {
            TotalRequests = records.Count,


            SuccessfulRequests =
                records.Count(x => x.StatusCode == 200),


            FailedRequests =
                records.Count(x => x.StatusCode != 200),


            TotalTokens =
                records.Sum(x => x.TotalTokens),


            AverageLatencyMs =
                records.Count == 0
                ? 0
                : records.Average(
                    x => x.LatencyMs)
        };
    }






    public async Task<IReadOnlyList<UsageRecord>> GetRecentAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {

        var records =
            await _usageStore.GetAllAsync(
                cancellationToken);


        return records
            .Take(limit)
            .ToList();
    }








    public async Task<object> GetByModelAsync(
        CancellationToken cancellationToken = default)
    {

        var records =
            await _usageStore.GetAllAsync(
                cancellationToken);



        return records
            .GroupBy(x => x.Model)
            .Select(x => new
            {
                Model = x.Key,


                Requests = x.Count(),


                TotalTokens =
                    x.Sum(r => r.TotalTokens),


                AverageLatencyMs =
                    x.Average(r => r.LatencyMs)

            })
            .OrderByDescending(
                x => x.Requests)
            .ToList();
    }









    public async Task<object> GetByNodeAsync(
        CancellationToken cancellationToken = default)
    {

        var records =
            await _usageStore.GetAllAsync(
                cancellationToken);



        return records
            .GroupBy(x => x.Node)
            .Select(x => new
            {
                Node = x.Key,


                Requests = x.Count(),


                Successful =
                    x.Count(r => r.StatusCode == 200),


                Failed =
                    x.Count(r => r.StatusCode != 200),


                AverageLatencyMs =
                    x.Average(r => r.LatencyMs)

            })
            .ToList();
    }









    public async Task<object> GetDailyUsageAsync(
        CancellationToken cancellationToken = default)
    {

        var records =
            await _usageStore.GetAllAsync(
                cancellationToken);



        return records
            .GroupBy(
                x => x.Timestamp.Date)

            .Select(x => new
            {
                Date =
                    x.Key,


                Requests =
                    x.Count(),


                Tokens =
                    x.Sum(r => r.TotalTokens)

            })

            .OrderBy(
                x => x.Date)

            .ToList();
    }
}
