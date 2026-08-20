using DataPdAI.Gateway.Models;
using DataPdAI.Gateway.Services;

namespace DataPdAI.Gateway.Tests;

public sealed class RoundRobinLoadBalancerTests
{
    [Fact]
    public void ReturnsNull_WhenNoNodes()
    {
        var balancer = new RoundRobinLoadBalancer();
        Assert.Null(balancer.SelectNode(Array.Empty<GpuNode>()));
    }

    [Fact]
    public void PrefersLowestActiveRequests()
    {
        var balancer = new RoundRobinLoadBalancer();
        var busy = Node("a");
        busy.IncrementActiveRequests();
        busy.IncrementActiveRequests();
        var free = Node("b");

        var selected = balancer.SelectNode([busy, free]);

        Assert.Equal("b", selected!.Name);
    }

    [Fact]
    public void RoundRobinsEqualCandidates()
    {
        var balancer = new RoundRobinLoadBalancer();
        var a = Node("a");
        var b = Node("b");

        var first = balancer.SelectNode([a, b])!.Name;
        var second = balancer.SelectNode([a, b])!.Name;

        Assert.NotEqual(first, second);
        Assert.Contains(first, new[] { "a", "b" });
        Assert.Contains(second, new[] { "a", "b" });
    }

    private static GpuNode Node(string name) =>
        new()
        {
            Name = name,
            BaseUrl = "http://localhost:8000",
            Weight = 100,
            MaxConcurrentRequests = 8,
            IsHealthy = true,
            AverageLatency = 10
        };
}
