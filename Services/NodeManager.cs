using System.Collections.Concurrent;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;

public class NodeManager : INodeManager
{
    private readonly ConcurrentDictionary<string, GpuNode> _nodes =
        new(StringComparer.OrdinalIgnoreCase);



    public IReadOnlyList<GpuNode> Nodes =>
        _nodes.Values.ToList();




    public NodeManager(
        IOptions<ClusterOptions> clusterOptions,
        INodeFactory nodeFactory)
    {

        foreach (var node in clusterOptions.Value.Nodes)
        {
            var gpuNode =
                nodeFactory.Create(node);


            // مهم:
            // تا اولین health check نیامده
            // Node را سالم فرض می‌کنیم
            gpuNode.IsHealthy = true;


            _nodes.TryAdd(
                gpuNode.Name,
                gpuNode);
        }
    }





    public IReadOnlyList<GpuNode> GetAllNodes()
    {
        return _nodes.Values.ToList();
    }





    public IReadOnlyList<GpuNode> GetHealthyNodes()
    {
        return _nodes.Values
            .Where(IsAvailable)
            .ToList();
    }





    public GpuNode? GetNode(
        string name)
    {
        _nodes.TryGetValue(
            name,
            out var node);

        return node;
    }





    public bool IsAvailable(
        GpuNode node)
    {
        return node.IsHealthy &&
               node.CircuitState != CircuitState.Open;
    }





    public void UpdateHealth(
        string nodeName,
        bool isHealthy,
        double latency,
        DateTime checkedAt)
    {

        if (!_nodes.TryGetValue(
            nodeName,
            out var node))
            return;



        lock (node)
        {
            node.IsHealthy = isHealthy;

            node.AverageLatency = latency;

            node.LastHealthCheck = checkedAt;
        }
    }





    public void ReportSuccess(
        string nodeName)
    {

        if (!_nodes.TryGetValue(
            nodeName,
            out var node))
            return;



        lock (node)
        {
            node.ConsecutiveFailures = 0;

            node.ConsecutiveSuccesses++;
        }
    }





    public void ReportFailure(
        string nodeName)
    {

        if (!_nodes.TryGetValue(
            nodeName,
            out var node))
            return;



        lock (node)
        {
            node.ConsecutiveFailures++;

            node.ConsecutiveSuccesses = 0;
        }
    }





    public void IncrementActiveRequests(
        string nodeName)
    {
        var node = GetNode(nodeName);

        node?.IncrementActiveRequests();
    }





    public void DecrementActiveRequests(
        string nodeName)
    {
        var node = GetNode(nodeName);

        node?.DecrementActiveRequests();
    }





    public void UpdateLatency(
        string nodeName,
        double latency)
    {

        if (!_nodes.TryGetValue(
            nodeName,
            out var node))
            return;



        lock (node)
        {
            node.AverageLatency = latency;
        }
    }
}