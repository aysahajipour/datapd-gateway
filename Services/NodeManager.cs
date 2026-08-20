using System.Collections.Concurrent;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;

public class NodeManager : INodeManager
{
    private const string DefaultModel = "Qwen/Qwen2.5-3B-Instruct-AWQ";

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
            if (!IsSafeNodeBaseUrl(entity.BaseUrl))
            {
                Console.WriteLine(
                    $"Skipping node '{entity.Name}' because BaseUrl is invalid or unsupported.");
                continue;
            }

            var gpuNode = new GpuNode
            {
                Name = entity.Name,
                BaseUrl = entity.BaseUrl.TrimEnd('/'),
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
                CurrentModel = DefaultModel
            };

            // If EF loaded the related Models navigation,
            // prefer the active model from the database.
            var activeModel =
                entity.Models?
                    .FirstOrDefault(m =>
                        m.IsActive &&
                        string.Equals(
                            m.Name,
                            DefaultModel,
                            StringComparison.OrdinalIgnoreCase))
                ?? entity.Models?
                    .FirstOrDefault(m => m.IsActive);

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
        var healthy =
            node.IsHealthy;

        var circuitClosed =
            node.CircuitState != CircuitState.Open;

        var hasCapacity =
            node.MaxConcurrentRequests > 0;

        var belowLimit =
            node.ActiveRequests <
            node.MaxConcurrentRequests;

        return
            healthy &&
            circuitClosed &&
            hasCapacity &&
            belowLimit;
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

    public static bool IsSafeNodeBaseUrl(string? baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
            return false;

        if (!Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri))
            return false;

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            return false;

        if (!string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Fragment))
            return false;

        return true;
    }
}
