using DataPdAI.Gateway.Interfaces;

namespace DataPdAI.Gateway.Services;


public sealed class UsageBackgroundWorker : BackgroundService
{
    private readonly IUsageQueue _queue;

    private readonly IServiceScopeFactory _scopeFactory;

    private readonly ILogger<UsageBackgroundWorker> _logger;



    public UsageBackgroundWorker(
        IUsageQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<UsageBackgroundWorker> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }



    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Usage Background Worker started.");


        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var usage =
                    await _queue.DequeueAsync(
                        stoppingToken);


                await ProcessUsageAsync(
                    usage,
                    stoppingToken);
            }


            catch (OperationCanceledException)
            {
                break;
            }


            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Usage background worker failed");


                await Task.Delay(
                    TimeSpan.FromSeconds(2),
                    stoppingToken);
            }
        }


        _logger.LogInformation(
            "Usage Background Worker stopped.");
    }




    private async Task ProcessUsageAsync(
        Models.UsageRecord usage,
        CancellationToken cancellationToken)
    {
        await using var scope =
            _scopeFactory.CreateAsyncScope();


        var usageStore =
            scope.ServiceProvider
            .GetRequiredService<IUsageStore>();


        await usageStore.AddAsync(
            usage,
            cancellationToken);


        _logger.LogInformation(
            "Usage saved asynchronously. Model={Model}, Tokens={Tokens}",
            usage.Model,
            usage.TotalTokens);
    }
}
