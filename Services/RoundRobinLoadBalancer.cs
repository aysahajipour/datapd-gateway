using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

public sealed class RoundRobinLoadBalancer
    : ILoadBalancer
{
    private int _counter;


    public GpuNode? SelectNode(
        IReadOnlyList<GpuNode> nodes)
    {
        if (nodes.Count == 0)
            return null;


        var index =
            Interlocked.Increment(
                ref _counter);


        return nodes[
            index % nodes.Count
        ];
    }
}