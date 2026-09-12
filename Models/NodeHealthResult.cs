namespace DataPdAI.Gateway.Models;

public class NodeHealthResult
{
    public bool IsHealthy { get; set; }

    public double Latency { get; set; }

    public DateTime CheckedAt { get; set; }

    public string? Error { get; set; }
}
