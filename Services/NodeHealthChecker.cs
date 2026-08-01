using System.Diagnostics;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;


public sealed class NodeHealthChecker : INodeHealthChecker
{

    private readonly HttpClient _httpClient;

    private readonly INodeManager _nodeManager;

    private readonly ILogger<NodeHealthChecker> _logger;



    public NodeHealthChecker(
        IHttpClientFactory factory,
        INodeManager nodeManager,
        ILogger<NodeHealthChecker> logger)
    {
        _httpClient =
            factory.CreateClient();

        _nodeManager = nodeManager;

        _logger = logger;
    }




    public async Task CheckAsync(
        GpuNode node,
        CancellationToken cancellationToken)
    {

        var stopwatch =
            Stopwatch.StartNew();


        try
        {

            var response =
                await _httpClient.GetAsync(
                    $"{node.BaseUrl}/health",
                    cancellationToken);



            stopwatch.Stop();


            var healthy =
                response.IsSuccessStatusCode;



            _nodeManager.UpdateHealth(
                node.Name,
                healthy,
                stopwatch.Elapsed.TotalMilliseconds,
                DateTime.UtcNow);



            if (healthy)
            {
                _logger.LogInformation(
                    "Node healthy {Node} {Latency}ms",
                    node.Name,
                    stopwatch.ElapsedMilliseconds);
            }
            else
            {
                _logger.LogWarning(
                    "Node unhealthy {Node}",
                    node.Name);
            }

        }
        catch (Exception ex)
        {

            stopwatch.Stop();


            _nodeManager.UpdateHealth(
                node.Name,
                false,
                stopwatch.Elapsed.TotalMilliseconds,
                DateTime.UtcNow);



            _logger.LogError(
                ex,
                "Health check failed {Node}",
                node.Name);
        }

    }
}