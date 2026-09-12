namespace DataPdAI.Gateway.Models;

public sealed class GatewayMetricsDto
{
    public long TotalRequests { get; init; }

    public long SuccessfulRequests { get; init; }

    public long FailedRequests { get; init; }

    public int ActiveRequests { get; init; }

    public double AverageLatencyMs { get; init; }

    public double SuccessRate { get; init; }
}
