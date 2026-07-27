using System.Threading;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

/// <summary>
/// Implements a thread-safe Round Robin load balancing strategy.
/// Returns an ordered list of healthy nodes that can be used
/// for retry and failover.
/// </summary>
public class RoundRobinLoadBalancer : ILoadBalancer
{
    private readonly INodeManager _nodeManager;

    private int _currentIndex = -1;

    public RoundRobinLoadBalancer(INodeManager nodeManager)
    {
        _nodeManager = nodeManager;
    }

    public IReadOnlyList<GpuNode> GetCandidateNodes()
    {
        //----------------------------------------------------
        // Get healthy nodes
        //----------------------------------------------------

        var healthyNodes = _nodeManager.GetHealthyNodes();

        if (healthyNodes.Count == 0)
            return Array.Empty<GpuNode>();

        //----------------------------------------------------
        // Select start index (Thread Safe)
        //----------------------------------------------------

        var startIndex = Interlocked.Increment(ref _currentIndex);

        startIndex %= healthyNodes.Count;

        //----------------------------------------------------
        // Build ordered candidate list
        //----------------------------------------------------

        var candidates = new List<GpuNode>(healthyNodes.Count);

        for (var i = 0; i < healthyNodes.Count; i++)
        {
            var index = (startIndex + i) % healthyNodes.Count;

            candidates.Add(healthyNodes[index]);
        }

        return candidates;
    }
}