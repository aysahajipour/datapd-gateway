namespace DataPdAI.Gateway.Models;

public sealed class NodeStatusDto
{
    public string Name { get; init; } = string.Empty;

    public string Url { get; init; } = string.Empty;

    public bool Healthy { get; init; }

    public int ActiveRequests { get; init; }

    public double AverageLatency { get; init; }

    public string CircuitState { get; init; } = string.Empty;

    public int ConsecutiveFailures { get; init; }

    public int ConsecutiveSuccesses { get; init; }
}