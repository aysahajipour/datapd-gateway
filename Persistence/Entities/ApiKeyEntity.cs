namespace DataPdAI.Gateway.Persistence.Entities;

public sealed class ApiKeyEntity
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string KeyHash { get; set; }
        = string.Empty;

    public string Name { get; set; }
        = string.Empty;

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;

    public DateTime? LastUsedAt { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public bool IsActive { get; set; }
        = true;

    /// <summary>
    /// JSON array of allowed model ids, e.g. ["Qwen/Qwen2.5-3B-Instruct-AWQ"].
    /// </summary>
    public string AllowedModelsJson { get; set; }
        = "[]";

    public UserEntity User { get; set; }
        = null!;

    public ICollection<UsageRecordEntity> UsageRecords { get; set; }
        = new List<UsageRecordEntity>();
}
