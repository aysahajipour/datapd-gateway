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

    private readonly IServiceScopeFactory _scopeFactory;


    public IReadOnlyList<GpuNode> Nodes =>
        _nodes.Values.ToList();



    public NodeManager(
        IOptions<ClusterOptions> clusterOptions,
        INodeFactory nodeFactory,
        IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;

        Console.WriteLine(
            $"Cluster nodes from config: {clusterOptions.Value.Nodes.Count}");

        foreach (var node in clusterOptions.Value.Nodes)
        {
            var gpuNode = nodeFactory.Create(node);

            gpuNode.IsHealthy = true;

            _nodes.TryAdd(
                gpuNode.Name,
                gpuNode);


            Console.WriteLine(
                $"Node loaded => {gpuNode.Name} | {gpuNode.BaseUrl}");
        }
        Console.WriteLine(
            $"Loaded Nodes Count: {_nodes.Count}");

        foreach (var n in _nodes.Values)
        {
            Console.WriteLine(
                $"NODE: {n.Name} URL:{n.BaseUrl} MODEL:{n.CurrentModel}");
        }
    }




    public async Task LoadNodesFromDatabaseAsync()
    {
        using var scope = _scopeFactory.CreateScope();

        var repository =
            scope.ServiceProvider
                .GetRequiredService<IGpuNodeRepository>();


        var entities =
            await repository.GetAllAsync();



        _nodes.Clear();


        foreach (var entity in entities)
        {
            var gpuNode = new GpuNode
            {
                Name = entity.Name,
                BaseUrl = entity.BaseUrl,
                Priority = entity.Priority,
                Weight = entity.Weight,
                CurrentLoad = entity.CurrentLoad,
                MaxConcurrentRequests = entity.MaxConcurrentRequests,
                IsHealthy = entity.IsHealthy,
                LastHealthCheck = entity.LastHeartbeat
            };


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
        foreach (var node in _nodes.Values)
        {
            Console.WriteLine(
                $"HEALTH DEBUG => {node.Name} | Healthy={node.IsHealthy} | Circuit={node.CircuitState}");
        }


        return _nodes.Values
            .Where(node =>
                node.IsHealthy &&
                node.CircuitState != CircuitState.Open &&
                node.MaxConcurrentRequests > 0 &&
                node.ActiveRequests < node.MaxConcurrentRequests)
            .ToList();
    }





    public GpuNode? GetNode(string name)
    {
        _nodes.TryGetValue(
            name,
            out var node);

        return node;
    }





    public bool IsAvailable(GpuNode node)
    {
        return node.IsHealthy
            && node.CircuitState != CircuitState.Open
            && node.MaxConcurrentRequests > 0
            && node.ActiveRequests < node.MaxConcurrentRequests;
    }





    public void UpdateHealth(
        string nodeName,
        bool isHealthy,
        double latency,
        DateTime checkedAt)
    {
        if (!_nodes.TryGetValue(nodeName, out var node))
            return;


        lock (node)
        {
            node.IsHealthy = isHealthy;
            node.AverageLatency = latency;
            node.LastHealthCheck = checkedAt;
        }
    }





    public void ReportSuccess(string nodeName)
    {
        if (!_nodes.TryGetValue(nodeName, out var node))
            return;


        lock (node)
        {
            node.ConsecutiveFailures = 0;
            node.ConsecutiveSuccesses++;
        }
    }





    public void ReportFailure(string nodeName)
    {
        if (!_nodes.TryGetValue(nodeName, out var node))
            return;


        lock (node)
        {
            node.ConsecutiveFailures++;
            node.ConsecutiveSuccesses = 0;
        }
    }





    public void IncrementActiveRequests(string nodeName)
    {
        GetNode(nodeName)
            ?.IncrementActiveRequests();
    }





    public void DecrementActiveRequests(string nodeName)
    {
        GetNode(nodeName)
            ?.DecrementActiveRequests();
    }





    public void UpdateLatency(
        string nodeName,
        double latency)
    {
        if (!_nodes.TryGetValue(nodeName, out var node))
            return;


        lock (node)
        {
            node.AverageLatency = latency;
        }
    }
}