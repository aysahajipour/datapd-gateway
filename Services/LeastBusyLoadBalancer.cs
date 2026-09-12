using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

public class LeastBusyLoadBalancer : ILoadBalancer
{
    private readonly INodeManager _nodeManager;


    public LeastBusyLoadBalancer(
        INodeManager nodeManager)
    {
        _nodeManager = nodeManager;
    }


    public GpuNode? SelectNode(
        IReadOnlyList<GpuNode> nodes)
    {
        if (nodes.Count == 0)
        {
            return null;
        }


        return nodes
            .OrderBy(node => CalculateScore(node))
            .ThenBy(node => node.AverageLatency)
            .FirstOrDefault();
    }



    private static double CalculateScore(
        GpuNode node)
    {
        var weight =
            Math.Max(1, node.Weight);


        return
            ((double)node.ActiveRequests / weight)
            +
            (node.QueueLength * 0.5);
    }
}
