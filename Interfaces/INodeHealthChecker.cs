using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface INodeHealthChecker
{
    Task CheckAsync(
        GpuNode node,
        CancellationToken cancellationToken);
}
