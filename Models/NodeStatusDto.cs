namespace DataPdAI.Gateway.Models;

public sealed class NodeStatusDto
{
    public string Name { get; set; } = string.Empty;


    public string BaseUrl { get; set; } = string.Empty;


    public bool IsHealthy { get; set; }


    public string CircuitState { get; set; } = string.Empty;


    public int ActiveRequests { get; set; }


    public int MaxConcurrentRequests { get; set; }


    public double AverageLatencyMs { get; set; }


    public int ConsecutiveFailures { get; set; }


    public int ConsecutiveSuccesses { get; set; }


    public DateTime LastHealthCheck { get; set; }
}
