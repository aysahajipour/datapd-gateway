using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface ILoadBalancer
{
    GpuNode? SelectNode(
        IReadOnlyList<GpuNode> nodes);
}
