namespace DataPdAI.Gateway.Persistence.Entities;

public sealed class ProviderEntity
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;
    public ICollection<ModelEntity> Models { get; set; }
    = new List<ModelEntity>();
}
