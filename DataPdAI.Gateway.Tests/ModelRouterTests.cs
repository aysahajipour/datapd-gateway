using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using DataPdAI.Gateway.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Tests;

public sealed class ModelRouterTests
{
    [Fact]
    public void ExactHealthyModel_IsSelected()
    {
        var router = CreateRouter(out var manager);
        var node = CreateNode("n1", "Qwen/A", healthy: true);
        Seed(manager, node);

        var candidates = router.GetCandidateNodes("Qwen/A");

        Assert.Single(candidates);
        Assert.Equal("n1", candidates[0].Name);
    }

    [Fact]
    public void Alias_IsResolved()
    {
        var router = CreateRouter(
            out var manager,
            aliases: new Dictionary<string, string>
            {
                ["Qwen/Qwen3-4B-AWQ"] = "Qwen/Qwen2.5-3B-Instruct-AWQ"
            });
        Seed(manager, CreateNode("n1", "Qwen/Qwen2.5-3B-Instruct-AWQ", healthy: true));

        var candidates = router.GetCandidateNodes("Qwen/Qwen3-4B-AWQ");

        Assert.Single(candidates);
    }

    [Fact]
    public void UnhealthyExactNode_IsNotSelected()
    {
        var router = CreateRouter(out var manager);
        Seed(manager, CreateNode("n1", "Qwen/A", healthy: false));

        Assert.Empty(router.GetCandidateNodes("Qwen/A"));
    }

    [Fact]
    public void UnknownModel_ReturnsEmpty()
    {
        var router = CreateRouter(out var manager);
        Seed(manager, CreateNode("n1", "Qwen/A", healthy: true));

        Assert.Empty(router.GetCandidateNodes("missing"));
    }

    [Fact]
    public void OpenCircuit_IsNotSelected()
    {
        var router = CreateRouter(out var manager);
        var node = CreateNode("n1", "Qwen/A", healthy: true);
        node.CircuitState = CircuitState.Open;
        Seed(manager, node);

        Assert.Empty(router.GetCandidateNodes("Qwen/A"));
    }

    private static ModelRouter CreateRouter(
        out FakeNodeManager manager,
        Dictionary<string, string>? aliases = null)
    {
        manager = new FakeNodeManager();
        return new ModelRouter(
            manager,
            Options.Create(new ModelRoutingOptions
            {
                Aliases = aliases ?? new Dictionary<string, string>()
            }),
            NullLogger<ModelRouter>.Instance);
    }

    private static void Seed(FakeNodeManager manager, params GpuNode[] nodes)
    {
        foreach (var node in nodes)
            manager.Add(node);
    }

    private static GpuNode CreateNode(string name, string model, bool healthy) =>
        new()
        {
            Name = name,
            BaseUrl = "http://localhost:8000",
            CurrentModel = model,
            IsHealthy = healthy,
            MaxConcurrentRequests = 8,
            Weight = 100
        };

    private sealed class FakeNodeManager : INodeManager
    {
        private readonly Dictionary<string, GpuNode> _nodes = new(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<GpuNode> Nodes => _nodes.Values.ToList();

        public void Add(GpuNode node) => _nodes[node.Name] = node;

        public Task LoadNodesFromDatabaseAsync() => Task.CompletedTask;

        public IReadOnlyList<GpuNode> GetAllNodes() => _nodes.Values.ToList();

        public IReadOnlyList<GpuNode> GetHealthyNodes() =>
            _nodes.Values.Where(n => n.IsHealthy && n.CircuitState != CircuitState.Open).ToList();

        public GpuNode? GetNode(string name) =>
            _nodes.TryGetValue(name, out var n) ? n : null;

        public bool IsAvailable(GpuNode node) =>
            node.IsHealthy &&
            node.CircuitState != CircuitState.Open &&
            node.ActiveRequests < node.MaxConcurrentRequests;

        public void UpdateHealth(string nodeName, bool isHealthy, double latency, DateTime checkedAt) { }
        public void ReportSuccess(string nodeName) { }
        public void ReportFailure(string nodeName) { }
        public void IncrementActiveRequests(string nodeName) { }
        public void DecrementActiveRequests(string nodeName) { }
        public void UpdateLatency(string nodeName, double latency) { }
    }
}
