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
            factory.CreateClient("NodeClient");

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

            using var timeoutCts =
                CancellationTokenSource
                .CreateLinkedTokenSource(
                    cancellationToken);


            timeoutCts.CancelAfter(
                TimeSpan.FromSeconds(3));



            var healthUrl =
                $"{node.BaseUrl}/health";



            _logger.LogInformation(
                "Health checking node {Node} => {Url}",
                node.Name,
                healthUrl);



            using var response =
                await _httpClient.GetAsync(
                    healthUrl,
                    timeoutCts.Token);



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
                    "Node healthy {Node} latency={Latency}ms",
                    node.Name,
                    stopwatch.ElapsedMilliseconds);

            }
            else
            {

                _logger.LogWarning(
                    "Node unhealthy {Node} status={Status}",
                    node.Name,
                    response.StatusCode);

            }

        }
        catch (OperationCanceledException)
        {

            stopwatch.Stop();


            _nodeManager.UpdateHealth(
                node.Name,
                false,
                stopwatch.Elapsed.TotalMilliseconds,
                DateTime.UtcNow);



            _logger.LogWarning(
                "Node health timeout {Node}",
                node.Name);

        }
        catch (Exception ex)
        {

            stopwatch.Stop();


            _nodeManager.UpdateHealth(
                node.Name,
                false,
                stopwatch.Elapsed.TotalMilliseconds,
                DateTime.UtcNow);



            _logger.LogWarning(
                ex,
                "Node health failed {Node}",
                node.Name);

        }
    }
}
