using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

/// <summary>
/// Defines the strategy used to select candidate GPU nodes for processing a request.
/// </summary>
public interface ILoadBalancer
{
    /// <summary>
    /// Returns an ordered list of healthy candidate nodes.
    /// The first node is the preferred choice, and the remaining nodes
    /// are used for retry and failover if needed.
    /// </summary>
    IReadOnlyList<GpuNode> GetCandidateNodes();
}