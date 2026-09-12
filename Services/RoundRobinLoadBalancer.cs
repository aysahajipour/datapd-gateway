using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

public sealed class RoundRobinLoadBalancer : ILoadBalancer
{
    private int _counter;

    public GpuNode? SelectNode(
        IReadOnlyList<GpuNode> nodes)
    {
        if (nodes == null || nodes.Count == 0)
            return null;

        // 1. کمترین درخواست فعال
        var minimumActiveRequests =
            nodes.Min(n => n.ActiveRequests);

        var candidates =
            nodes
                .Where(n => n.ActiveRequests == minimumActiveRequests)
                .ToList();

        // 2. بیشترین Weight
        var highestWeight =
            candidates.Max(n => n.Weight);

        candidates =
            candidates
                .Where(n => n.Weight == highestWeight)
                .ToList();

        // 3. کمترین Latency
        var minimumLatency =
            candidates.Min(n => n.AverageLatency);

        candidates =
            candidates
                .Where(n => n.AverageLatency == minimumLatency)
                .ToList();

        // 4. اگر فقط یکی ماند
        if (candidates.Count == 1)
            return candidates[0];

        // 5. Round Robin بین مساوی‌ها
        var index =
            Math.Abs(
                Interlocked.Increment(ref _counter))
            % candidates.Count;

        return candidates[index];
    }
}
