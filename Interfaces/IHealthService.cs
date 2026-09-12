using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface IHealthService
{
    Task CheckNodeAsync(
        GpuNode node,
        CancellationToken cancellationToken = default);
}
