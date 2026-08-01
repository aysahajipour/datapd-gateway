using DataPdAI.Gateway.Interfaces;

namespace DataPdAI.Gateway.Services;


public sealed class NodeHealthBackgroundWorker
    : BackgroundService
{

    private readonly INodeManager _nodeManager;

    private readonly INodeHealthChecker _checker;

    private readonly ILogger<NodeHealthBackgroundWorker> _logger;



    public NodeHealthBackgroundWorker(
        INodeManager nodeManager,
        INodeHealthChecker checker,
        ILogger<NodeHealthBackgroundWorker> logger)
    {
        _nodeManager = nodeManager;
        _checker = checker;
        _logger = logger;
    }




    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {

        _logger.LogInformation(
            "Node Health Worker started");


        while (!stoppingToken.IsCancellationRequested)
        {

            var nodes =
                _nodeManager.GetAllNodes();



            foreach (var node in nodes)
            {
                await _checker.CheckAsync(
                    node,
                    stoppingToken);
            }



            await Task.Delay(
                TimeSpan.FromSeconds(10),
                stoppingToken);
        }

    }
}