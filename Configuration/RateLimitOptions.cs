namespace DataPdAI.Gateway.Configuration;

public class RateLimitOptions
{
    public const string SectionName = "RateLimit";


    public bool Enabled { get; set; } = true;


    // Maximum requests per minute
    public int RequestsPerMinute { get; set; } = 60;


    // Maximum simultaneous requests per API key
    public int MaxConcurrentRequests { get; set; } = 5;

    public int BurstSize { get; set; } = 10;

    public int QueueLimit { get; set; } = 0;
}