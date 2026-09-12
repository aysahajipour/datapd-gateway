using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface INodeMonitoringService
{
    IReadOnlyList<NodeStatusDto> GetAll();

    IReadOnlyList<NodeStatusDto> GetHealthy();

    NodeStatusDto? Get(string name);
}
