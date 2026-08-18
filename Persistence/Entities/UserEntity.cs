namespace DataPdAI.Gateway.Persistence.Entities;

public sealed class UserEntity
{
    public Guid Id { get; set; }

    public string Email { get; set; }
        = string.Empty;

    public string Name { get; set; }
        = string.Empty;

    public string PasswordHash { get; set; }
        = string.Empty;

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;

    public DateTime? LastLogin { get; set; }

    public bool IsActive { get; set; }
        = true;

    public string? PhoneNumber { get; set; }

    public bool PhoneVerified { get; set; }

    public string? GoogleSubjectId { get; set; }

    public ICollection<ApiKeyEntity> ApiKeys { get; set; }
        = new List<ApiKeyEntity>();

    public ICollection<OtpCodeEntity> OtpCodes { get; set; }
        = new List<OtpCodeEntity>();
}
