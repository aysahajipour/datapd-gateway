namespace DataPdAI.Gateway.Models;

public class NodeMetrics
{
    public string NodeName { get; set; } = string.Empty;


    public int TotalRequests { get; set; }


    public int SuccessfulRequests { get; set; }


    public int FailedRequests { get; set; }


    public double AverageLatencyMs { get; set; }


    public DateTime? LastRequestAt { get; set; }
}
