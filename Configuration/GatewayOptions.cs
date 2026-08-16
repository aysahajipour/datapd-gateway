namespace DataPdAI.Gateway.Configuration;

public class GatewayOptions
{
    public const string SectionName = "Gateway";

    public int HealthCheckIntervalSeconds { get; set; } = 5;

    public int RequestTimeoutSeconds { get; set; } = 120;

    public int MaxQueueLength { get; set; } = 500;

    public string LoadBalancingStrategy { get; set; } = "LeastBusy";

    /// <summary>
    /// Fallback model name when a node has no active Model row.
    /// Keep this aligned with seed / ApiKey:DefaultAllowedModels.
    /// </summary>
    public string DefaultModel { get; set; } = string.Empty;

    /// <summary>
    /// Local vLLM / inference base URL used when seeding the default GPU node.
    /// Docker hosts should set this to http://host.docker.internal:8000.
    /// </summary>
    public string InferenceNodeUrl { get; set; } = "http://localhost:8000";

    public bool EnableRequestLogging { get; set; } = true;

    public bool EnableMetrics { get; set; } = false;
}


