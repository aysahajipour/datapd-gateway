using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Tests;

public sealed class NodeManagerTests
{
    [Fact]
    public void IsAvailable_OpenCircuitWithHealthyNodeAndCapacity_ReturnsTrue()
    {
        var clusterOptions = Options.Create(new ClusterOptions
        {
            Nodes =
            [
                new GpuNodeOptions
                {
                    Name = "test-node",
                    BaseUrl = "http://localhost:8000",
                    Model = "Qwen/Qwen3-14B-AWQ",
                    MaxConcurrentRequests = 10,
                    Weight = 1
                }
            ]
        });

        var gatewayOptions = Options.Create(new GatewayOptions
        {
            DefaultModel = "Qwen/Qwen3-14B-AWQ"
        });

        using var provider = new ServiceCollection().BuildServiceProvider();

        var manager = new NodeManager(
            clusterOptions,
            gatewayOptions,
            new NodeFactory(),
            provider.GetRequiredService<IServiceScopeFactory>());

        var node = manager.GetNode("test-node");

        Assert.NotNull(node);

        node!.CircuitState = DataPdAI.Gateway.Models.CircuitState.Open;
        node.CircuitOpenedAt = DateTime.UtcNow;
        
        Assert.True(node.IsHealthy);
        Assert.Equal(0, node.ActiveRequests);
        Assert.True(manager.IsAvailable(node));

        var healthyNodes = manager.GetHealthyNodes();
        Assert.Contains(node, healthyNodes);
    }
}
