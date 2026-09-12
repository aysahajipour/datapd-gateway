using DataPdAI.Gateway.Interfaces;

namespace DataPdAI.Gateway.Services;

public sealed class NodeHealthBackgroundWorker
    : BackgroundService
{

    private readonly INodeManager _nodeManager;

    private readonly IServiceScopeFactory _scopeFactory;

    private readonly ILogger<NodeHealthBackgroundWorker> _logger;



    public NodeHealthBackgroundWorker(
        IServiceScopeFactory scopeFactory,
        INodeManager nodeManager,
        ILogger<NodeHealthBackgroundWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _nodeManager = nodeManager;
        _logger = logger;
    }



    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {

        _logger.LogInformation(
            "Node Health Worker started");



        while (!stoppingToken.IsCancellationRequested)
        {

            try
            {

                var nodes =
                    _nodeManager.GetAllNodes();



                using var scope =
                    _scopeFactory.CreateScope();



                var healthService =
                    scope.ServiceProvider
                    .GetRequiredService<IHealthService>();



                foreach (var node in nodes)
                {

                    await healthService.CheckNodeAsync(
                        node,
                        stoppingToken);

                }

            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {

                _logger.LogError(
                    ex,
                    "Node health worker cycle failed");

            }



            try
            {

                await Task.Delay(
                    TimeSpan.FromSeconds(10),
                    stoppingToken);

            }
            catch (OperationCanceledException)
            {
                break;
            }

        }


        _logger.LogInformation(
            "Node Health Worker stopped");

    }
}
