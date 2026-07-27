namespace DataPdAI.Gateway.Configuration;

public class GatewayOptions
{
    public const string SectionName = "Gateway";

    public int HealthCheckIntervalSeconds { get; set; } = 5;

    public int RequestTimeoutSeconds { get; set; } = 120;

    public int MaxQueueLength { get; set; } = 500;

    public string LoadBalancingStrategy { get; set; } = "LeastBusy";

    public bool EnableRequestLogging { get; set; } = true;

    public bool EnableMetrics { get; set; } = true;
}


