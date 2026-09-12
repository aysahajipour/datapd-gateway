namespace DataPdAI.Gateway.Models;

public sealed class UsageStatistics
{
    public int TotalRequests { get; init; }

    public int SuccessfulRequests { get; init; }

    public int FailedRequests { get; init; }

    public int TotalPromptTokens { get; init; }

    public int TotalCompletionTokens { get; init; }

    public int TotalTokens { get; init; }

    public double AverageLatencyMs { get; init; }


    public IReadOnlyList<ModelUsageStatistics> Models { get; init; }
        = Array.Empty<ModelUsageStatistics>();


    public IReadOnlyList<NodeUsageStatistics> Nodes { get; init; }
        = Array.Empty<NodeUsageStatistics>();
}



public sealed class ModelUsageStatistics
{
    public string Name { get; init; }
        = string.Empty;

    public int Requests { get; init; }
}



public sealed class NodeUsageStatistics
{
    public string Name { get; init; }
        = string.Empty;

    public int Requests { get; init; }
}
