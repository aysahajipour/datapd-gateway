using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface INodeClient
{
    Task<NodeHealthResult> CheckHealthAsync(
        GpuNode node,
        CancellationToken cancellationToken = default);
}
