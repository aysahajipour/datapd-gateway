using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;


public sealed class HealthMonitorBackgroundService : BackgroundService
{

    private readonly IServiceScopeFactory _scopeFactory;

    private readonly INodeManager _nodeManager;

    private readonly GatewayOptions _options;

    private readonly ILogger<HealthMonitorBackgroundService> _logger;



    public HealthMonitorBackgroundService(
        IServiceScopeFactory scopeFactory,
        INodeManager nodeManager,
        IOptions<GatewayOptions> options,
        ILogger<HealthMonitorBackgroundService> logger)
    {

        _scopeFactory = scopeFactory;

        _nodeManager = nodeManager;

        _options = options.Value;

        _logger = logger;

    }





    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {

        _logger.LogInformation(
            "Health monitor started.");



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




                var tasks =
                    nodes.Select(node =>
                        healthService.CheckNodeAsync(
                            node,
                            stoppingToken));



                await Task.WhenAll(tasks);

            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {

                _logger.LogError(
                    ex,
                    "Health check cycle failed.");

            }





            try
            {

                await Task.Delay(
                    TimeSpan.FromSeconds(
                        _options.HealthCheckIntervalSeconds),
                    stoppingToken);

            }
            catch (OperationCanceledException)
            {
                break;
            }

        }



        _logger.LogInformation(
            "Health monitor stopped.");

    }
}
