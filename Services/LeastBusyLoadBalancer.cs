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

    public IReadOnlyList<GpuNode> GetCandidateNodes()
    {
        //----------------------------------------------------
        // Healthy Nodes
        //----------------------------------------------------

        var healthyNodes =
            _nodeManager.GetHealthyNodes();

        if (healthyNodes.Count == 0)
        {
            return Array.Empty<GpuNode>();
        }

        //----------------------------------------------------
        // Weighted Score
        //
        // Lower Score = Better Node
        //----------------------------------------------------

        return healthyNodes
            .OrderBy(node => CalculateScore(node))
            .ThenBy(node => node.AverageLatency)
            .ToList();
    }

    //----------------------------------------------------
    // Score Calculation
    //----------------------------------------------------

    private static double CalculateScore(
        GpuNode node)
    {
        var weight =
            Math.Max(1, node.Weight);

        return
            ((double)node.ActiveRequests / weight)
            + (node.QueueLength * 0.5);
    }
}