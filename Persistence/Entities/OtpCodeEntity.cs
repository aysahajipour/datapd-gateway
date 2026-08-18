namespace DataPdAI.Gateway.Persistence.Entities;

public sealed class OtpCodeEntity
{
    public Guid Id { get; set; }

    public Guid? UserId { get; set; }

    public UserEntity? User { get; set; }

    public string PhoneNumber { get; set; } = string.Empty;

    public string CodeHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime ExpiresAt { get; set; }

    public int Attempts { get; set; }

    public int MaxAttempts { get; set; }

    public DateTime? UsedAt { get; set; }

    public Guid RequestId { get; set; }

    public bool IsUsed => UsedAt is not null;
}
