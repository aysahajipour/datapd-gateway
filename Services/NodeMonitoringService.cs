using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;


public sealed class NodeMonitoringService
    : INodeMonitoringService
{

    private readonly INodeManager _nodeManager;



    public NodeMonitoringService(
        INodeManager nodeManager)
    {
        _nodeManager = nodeManager;
    }




    public IReadOnlyList<NodeStatusDto> GetAll()
    {
        return _nodeManager
            .GetAllNodes()
            .Select(Map)
            .ToList();
    }




    public IReadOnlyList<NodeStatusDto> GetHealthy()
    {
        return _nodeManager
            .GetHealthyNodes()
            .Select(Map)
            .ToList();
    }





    public NodeStatusDto? Get(string name)
    {
        var node =
            _nodeManager.GetNode(name);


        if (node == null)
            return null;


        return Map(node);
    }





    private static NodeStatusDto Map(
        GpuNode node)
    {
        return new NodeStatusDto
        {
            Name = node.Name,

            BaseUrl = node.BaseUrl,

            IsHealthy = node.IsHealthy,

            CircuitState =
                node.CircuitState.ToString(),

            ActiveRequests =
                node.ActiveRequests,

            MaxConcurrentRequests =
                node.MaxConcurrentRequests,

            AverageLatencyMs =
                node.AverageLatency,

            ConsecutiveFailures =
                node.ConsecutiveFailures,

            ConsecutiveSuccesses =
                node.ConsecutiveSuccesses,

            LastHealthCheck =
                node.LastHealthCheck
        };
    }
}
