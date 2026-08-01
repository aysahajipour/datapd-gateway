using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

public sealed class AdminService : IAdminService
{
    private readonly INodeManager _nodeManager;
    private readonly IMetricsService _metricsService;

    public AdminService(
        INodeManager nodeManager,
        IMetricsService metricsService)
    {
        _nodeManager = nodeManager;
        _metricsService = metricsService;
    }

    public IReadOnlyList<NodeStatusDto> GetNodes()
    {
        return _nodeManager
            .GetAllNodes()
            .Select(node => new NodeStatusDto
            {
                Name = node.Name,
                Url = node.BaseUrl,
                Healthy = node.IsHealthy,
                ActiveRequests = node.ActiveRequests,
                AverageLatency = node.AverageLatency,
                CircuitState = node.CircuitState.ToString(),
                ConsecutiveFailures = node.ConsecutiveFailures,
                ConsecutiveSuccesses = node.ConsecutiveSuccesses
            })
            .ToList();
    }

    public GatewayMetricsDto GetMetrics()
    {
        var metrics =
            _metricsService.GetMetrics();

        var total =
            metrics.TotalRequests;

        double successRate = 0;

        if (total > 0)
        {
            successRate =
                (double)metrics.SuccessfulRequests
                / total
                * 100;
        }

        return new GatewayMetricsDto
        {
            TotalRequests = metrics.TotalRequests,

            SuccessfulRequests = metrics.SuccessfulRequests,

            FailedRequests = metrics.FailedRequests,

            ActiveRequests = metrics.ActiveRequests,

            AverageLatencyMs = metrics.AverageLatencyMs,

            SuccessRate = Math.Round(successRate, 2)
        };
    }
}