namespace DataPdAI.Gateway.Interfaces;

using DataPdAI.Gateway.Models;

public interface IMetricsService
{
    void RecordRequest();

    void RecordSuccess(
        double latency,
        string nodeName);

    void RecordFailure(
        string nodeName);

    void IncrementActiveRequests();

    void DecrementActiveRequests();

    GatewayMetrics GetMetrics();

    void Reset();
}
