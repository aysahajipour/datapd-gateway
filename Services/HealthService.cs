using System.Diagnostics;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

public class HealthService : IHealthService
{
    private readonly INodeManager _nodeManager;
    private readonly INodeClient _nodeClient;
    private readonly ILogger<HealthService> _logger;

    public HealthService(
        INodeManager nodeManager,
        INodeClient nodeClient,
        ILogger<HealthService> logger)
    {
        _nodeManager = nodeManager;
        _nodeClient = nodeClient;
        _logger = logger;
    }

    public async Task CheckNodeAsync(
        GpuNode node,
        CancellationToken cancellationToken = default)
    {
        var result =
            await _nodeClient.CheckHealthAsync(
                node,
                cancellationToken);

        _nodeManager.UpdateHealth(
            node.Name,
            result.IsHealthy,
            result.Latency,
            result.CheckedAt);

        if (result.IsHealthy)
        {
            _logger.LogInformation(
                "Node {Node} healthy. Latency {Latency:F2} ms",
                node.Name,
                result.Latency);

            return;
        }

        _logger.LogWarning(
            "Node {Node} unhealthy. Error={Error}",
            node.Name,
            result.Error ?? "Unknown");
    }
}
