namespace DataPdAI.Gateway.Persistence.Entities;

public sealed class GpuNodeEntity
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = string.Empty;

    public int Priority { get; set; }

    public int Weight { get; set; }

    public int CurrentLoad { get; set; }

    public int MaxConcurrentRequests { get; set; }

    public bool IsHealthy { get; set; }

    public DateTime LastHeartbeat { get; set; }

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;
    public ICollection<ModelEntity> Models { get; set; }
    = new List<ModelEntity>();
}
