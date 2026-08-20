using System.Net;
using System.Text;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using DataPdAI.Gateway.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace DataPdAI.Gateway.Tests;

public sealed class ModelRegistryTests
{
    [Fact]
    public async Task HealthyNode_ReturnsOpenAiCompatibleModels()
    {
        var registry = Create(
            nodes: [Node("Local-GPU", "http://node-a")],
            handler: _ => JsonOk("""{"data":[{"id":"Qwen/Qwen2.5-3B-Instruct-AWQ"}]}"""));

        var models = await registry.GetModelsAsync();

        Assert.Single(models);
        var json = System.Text.Json.JsonSerializer.Serialize(models[0]);
        Assert.Contains("Qwen/Qwen2.5-3B-Instruct-AWQ", json);
        Assert.Contains("\"object\":\"model\"", json.Replace(" ", ""));
        Assert.DoesNotContain("ClientSecret", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task MultipleNodes_DeduplicateModelIds()
    {
        var registry = Create(
            nodes:
            [
                Node("a", "http://node-a"),
                Node("b", "http://node-b")
            ],
            handler: _ => JsonOk("""{"data":[{"id":"same-model"}]}"""));

        var models = await registry.GetModelsAsync();

        Assert.Single(models);
    }

    [Fact]
    public async Task UnhealthyUpstream_IsSkipped()
    {
        var registry = Create(
            nodes: [Node("Local-GPU", "http://node-a")],
            handler: _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        var models = await registry.GetModelsAsync();

        Assert.Empty(models);
    }

    [Fact]
    public async Task NoNodes_ReturnsEmpty()
    {
        var registry = Create(nodes: [], handler: _ => JsonOk("""{"data":[]}"""));

        Assert.Empty(await registry.GetModelsAsync());
    }

    [Fact]
    public async Task UpstreamFailure_DoesNotThrow()
    {
        var registry = Create(
            nodes: [Node("Local-GPU", "http://node-a")],
            handler: _ => throw new HttpRequestException("boom"));

        var models = await registry.GetModelsAsync();

        Assert.Empty(models);
    }

    private static ModelRegistry Create(
        IReadOnlyList<GpuNode> nodes,
        Func<HttpRequestMessage, HttpResponseMessage> handler)
    {
        var manager = new StubNodeManager(nodes);
        var factory = new StubHttpClientFactory(new StubHandler(handler));
        return new ModelRegistry(factory, manager, NullLogger<ModelRegistry>.Instance);
    }

    private static GpuNode Node(string name, string url) =>
        new()
        {
            Name = name,
            BaseUrl = url,
            IsHealthy = true,
            MaxConcurrentRequests = 8,
            CurrentModel = "model"
        };

    private static HttpResponseMessage JsonOk(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class StubNodeManager : INodeManager
    {
        private readonly IReadOnlyList<GpuNode> _nodes;

        public StubNodeManager(IReadOnlyList<GpuNode> nodes) => _nodes = nodes;

        public IReadOnlyList<GpuNode> Nodes => _nodes;
        public Task LoadNodesFromDatabaseAsync() => Task.CompletedTask;
        public IReadOnlyList<GpuNode> GetAllNodes() => _nodes;
        public IReadOnlyList<GpuNode> GetHealthyNodes() => _nodes.Where(n => n.IsHealthy).ToList();
        public GpuNode? GetNode(string name) => _nodes.FirstOrDefault(n => n.Name == name);
        public bool IsAvailable(GpuNode node) => node.IsHealthy;
        public void UpdateHealth(string nodeName, bool isHealthy, double latency, DateTime checkedAt) { }
        public void ReportSuccess(string nodeName) { }
        public void ReportFailure(string nodeName) { }
        public void IncrementActiveRequests(string nodeName) { }
        public void DecrementActiveRequests(string nodeName) { }
        public void UpdateLatency(string nodeName, double latency) { }
    }

    private sealed class StubHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpMessageHandler _handler;

        public StubHttpClientFactory(HttpMessageHandler handler) => _handler = handler;

        public HttpClient CreateClient(string name) => new(_handler) { Timeout = TimeSpan.FromSeconds(5) };
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) => _handler = handler;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(_handler(request));
    }
}
