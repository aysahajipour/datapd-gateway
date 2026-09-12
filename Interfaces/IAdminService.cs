using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface IAdminService
{
    IReadOnlyList<NodeStatusDto> GetNodes();

    GatewayMetricsDto GetMetrics();
}
