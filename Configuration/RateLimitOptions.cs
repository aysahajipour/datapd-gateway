namespace DataPdAI.Gateway.Configuration;

public sealed class RateLimitOptions
{
    public bool Enabled { get; set; } = true;

    public int RequestsPerMinute { get; set; } = 60;

    public int MaxConcurrentRequests { get; set; } = 5;
}
