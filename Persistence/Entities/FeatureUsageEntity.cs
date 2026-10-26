namespace DataPdAI.Gateway.Persistence.Entities;
public sealed class FeatureUsageEntity
{
    public Guid RequestId { get; set; }
    public string Feature { get; set; } = "";
    public DateTime Timestamp { get; set; }
    public Guid? UserId { get; set; }
    public string Outcome { get; set; } = "";
    public double DurationMs { get; set; }
}
