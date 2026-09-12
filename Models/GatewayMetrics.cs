namespace DataPdAI.Gateway.Models;

public class GatewayMetrics
{
    //----------------------------------------------------
    // Request Statistics
    //----------------------------------------------------

    public int TotalRequests { get; set; }

    public int SuccessfulRequests { get; set; }

    public int FailedRequests { get; set; }


    //----------------------------------------------------
    // Runtime Statistics
    //----------------------------------------------------

    public int ActiveRequests { get; set; }


    //----------------------------------------------------
    // Performance
    //----------------------------------------------------

    public double AverageLatencyMs { get; set; }


    //----------------------------------------------------
    // Node Statistics
    //----------------------------------------------------

    public IReadOnlyList<NodeMetrics> Nodes { get; set; }
        = Array.Empty<NodeMetrics>();


    //----------------------------------------------------
    // Service Info
    //----------------------------------------------------

    public DateTime StartedAt { get; set; }


    public double UptimeSeconds =>
        (DateTime.UtcNow - StartedAt)
        .TotalSeconds;
}
