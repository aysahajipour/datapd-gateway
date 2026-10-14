using System.Collections.Concurrent;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;

public class NodeManager : INodeManager
{
    private readonly ConcurrentDictionary<string, GpuNode> _nodes =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly string _defaultModel;

    public IReadOnlyList<GpuNode> Nodes =>
        _nodes.Values.ToList();

    public NodeManager(
        IOptions<ClusterOptions> clusterOptions,
        IOptions<GatewayOptions> gatewayOptions,
        INodeFactory nodeFactory,
        IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
        _defaultModel = gatewayOptions.Value.DefaultModel ?? string.Empty;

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
                $"NODE: {n.Name} | " +
                $"URL:{n.BaseUrl} | " +
                $"MODEL:{n.CurrentModel}");
        }
    }

    public async Task LoadNodesFromDatabaseAsync()
    {
        using var scope =
            _scopeFactory.CreateScope();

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
                MaxConcurrentRequests =
                    entity.MaxConcurrentRequests,

                IsHealthy = entity.IsHealthy,

                LastHealthCheck =
                    entity.LastHeartbeat,

                // Temporary:
                // Currently running only this model.
                CurrentModel = _defaultModel
            };

            // Prefer the configured default model when it is active
            // on this node. Fall back to the first active model only
            // when the configured default is not available.
            var activeModel =
                entity.Models?
                    .FirstOrDefault(m =>
                        m.IsActive &&
                        string.Equals(
                            m.Name,
                            _defaultModel,
                            StringComparison.OrdinalIgnoreCase));

            if (activeModel == null)
            {
                activeModel =
                    entity.Models?
                        .FirstOrDefault(m => m.IsActive);
            }

            if (activeModel != null &&
                !string.IsNullOrWhiteSpace(activeModel.Name))
            {
                gpuNode.CurrentModel =
                    activeModel.Name;
            }

            _nodes.TryAdd(
                gpuNode.Name,
                gpuNode);

            Console.WriteLine(
                $"DB NODE => {gpuNode.Name} | " +
                $"URL:{gpuNode.BaseUrl} | " +
                $"MODEL:{gpuNode.CurrentModel} | " +
                $"HEALTHY:{gpuNode.IsHealthy} | " +
                $"MAX:{gpuNode.MaxConcurrentRequests}");
        }

        Console.WriteLine(
            $"Loaded Nodes From Database: {_nodes.Count}");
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
                $"HEALTH DEBUG => " +
                $"{node.Name} | " +
                $"Healthy={node.IsHealthy} | " +
                $"Model={node.CurrentModel} | " +
                $"Active={node.ActiveRequests} | " +
                $"Max={node.MaxConcurrentRequests} | " +
                $"Circuit={node.CircuitState}");
        }

        return _nodes.Values
            .Where(node =>
                node.IsHealthy &&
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
        Console.WriteLine(
            $"ISAVAILABLE DEBUG => " +
            $"{node.Name} | " +
            $"Healthy={node.IsHealthy} | " +
            $"Circuit={node.CircuitState} | " +
            $"Max={node.MaxConcurrentRequests} | " +
            $"Active={node.ActiveRequests}");

        var healthy =
            node.IsHealthy;

        var circuitClosed =
            node.CircuitState != CircuitState.Open;

        var hasCapacity =
            node.MaxConcurrentRequests > 0;

        var belowLimit =
            node.ActiveRequests <
            node.MaxConcurrentRequests;

        var available =
            healthy &&
            hasCapacity &&
            belowLimit;

        Console.WriteLine(
            $"ISAVAILABLE RESULT => " +
            $"{node.Name} | " +
            $"Healthy={healthy} | " +
            $"CircuitClosed={circuitClosed} | " +
            $"HasCapacity={hasCapacity} | " +
            $"BelowLimit={belowLimit} | " +
            $"AVAILABLE={available}");

        return available;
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
        {
            return;
        }

        lock (node)
        {
            node.IsHealthy =
                isHealthy;

            node.AverageLatency =
                latency;

            node.LastHealthCheck =
                checkedAt;
        }

        Console.WriteLine(
            $"HEALTH UPDATE => " +
            $"{node.Name} | " +
            $"Healthy={node.IsHealthy} | " +
            $"Latency={node.AverageLatency}ms | " +
            $"Model={node.CurrentModel}");
    }

    public void ReportSuccess(
        string nodeName)
    {
        if (!_nodes.TryGetValue(
                nodeName,
                out var node))
        {
            return;
        }

        lock (node)
        {
            node.ConsecutiveSuccesses++;
            node.ConsecutiveFailures = 0;

            if (node.CircuitState ==
                CircuitState.HalfOpen)
            {
                node.CircuitState =
                    CircuitState.Closed;

                node.CircuitOpenedAt =
                    null;
            }
        }
    }

    public void ReportFailure(
        string nodeName)
    {
        if (!_nodes.TryGetValue(
                nodeName,
                out var node))
        {
            return;
        }

        lock (node)
        {
            node.ConsecutiveFailures++;
            node.ConsecutiveSuccesses = 0;
        }
    }

    public void IncrementActiveRequests(
        string nodeName)
    {
        if (!_nodes.TryGetValue(
                nodeName,
                out var node))
        {
            return;
        }

        node.IncrementActiveRequests();

        Console.WriteLine(
            $"ACTIVE REQUEST +1 => " +
            $"{node.Name} | " +
            $"Active={node.ActiveRequests} | " +
            $"Max={node.MaxConcurrentRequests}");
    }

    public void DecrementActiveRequests(
        string nodeName)
    {
        if (!_nodes.TryGetValue(
                nodeName,
                out var node))
        {
            return;
        }

        node.DecrementActiveRequests();

        Console.WriteLine(
            $"ACTIVE REQUEST -1 => " +
            $"{node.Name} | " +
            $"Active={node.ActiveRequests} | " +
            $"Max={node.MaxConcurrentRequests}");
    }

    public void UpdateLatency(
        string nodeName,
        double latency)
    {
        if (!_nodes.TryGetValue(
                nodeName,
                out var node))
        {
            return;
        }

        lock (node)
        {
            node.AverageLatency =
                latency;
        }
    }

    public void UpdateLoad(
        string nodeName,
        int currentLoad)
    {
        if (!_nodes.TryGetValue(
                nodeName,
                out var node))
        {
            return;
        }

        lock (node)
        {
            node.CurrentLoad =
                currentLoad;
        }
    }

    public void UpdateQueueLength(
        string nodeName,
        int queueLength)
    {
        if (!_nodes.TryGetValue(
                nodeName,
                out var node))
        {
            return;
        }

        lock (node)
        {
            node.QueueLength =
                queueLength;
        }
    }
}
