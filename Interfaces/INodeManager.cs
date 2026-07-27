using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface INodeManager
{
    IReadOnlyList<GpuNode> Nodes { get; }

    IReadOnlyList<GpuNode> GetAllNodes();

    IReadOnlyList<GpuNode> GetHealthyNodes();

    GpuNode? GetNode(string name);

    bool IsAvailable(GpuNode node);


    void UpdateHealth(
        string nodeName,
        bool isHealthy,
        double latency,
        DateTime checkedAt);


    void ReportSuccess(
        string nodeName);


    void ReportFailure(
        string nodeName);


    void IncrementActiveRequests(
        string nodeName);


    void DecrementActiveRequests(
        string nodeName);


    void UpdateLatency(
        string nodeName,
        double latency);
}