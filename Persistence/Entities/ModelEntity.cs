namespace DataPdAI.Gateway.Persistence.Entities;

public sealed class ModelEntity
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Provider { get; set; } = string.Empty;

    public int ContextWindow { get; set; }

    public int MaxTokens { get; set; }

    public bool SupportsStreaming { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;

    // --------------------------
    // Relation
    // --------------------------
    public Guid ProviderId { get; set; }

    public ProviderEntity ProviderEntity { get; set; }
        = null!;

    public Guid GpuNodeId { get; set; }

    public GpuNodeEntity GpuNode { get; set; }
        = null!;
}