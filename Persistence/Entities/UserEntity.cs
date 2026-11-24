namespace DataPdAI.Gateway.Persistence.Entities;

public sealed class UserEntity
{
    public DateTime? DeletedAt { get; set; }
    public int? MonthlyRequestLimit { get; set; }
    public int UsageMonth { get; set; }
    public int MonthlyRequests { get; set; }
    public long TotalRequests { get; set; }
    public bool IsAdmin { get; set; }
    public Guid? SalesOwnerId { get; set; }
    public Guid Id { get; set; }

    /// <summary>
    /// Nullable since phone-first registration does not collect an email.
    /// Google sign-in and legacy password accounts still populate it.
    /// </summary>
    public string? Email { get; set; }

    public string Name { get; set; }
        = string.Empty;

    public string PasswordHash { get; set; }
        = string.Empty;

    /// <summary>As entered by the user, already normalized to SMS.ir digits.</summary>
    public string? Phone { get; set; }

    /// <summary>Normalized lookup key (10 digits starting with 9).</summary>
    public string? NormalizedPhone { get; set; }

    /// <summary>Set only after a successful OTP verification.</summary>
    public DateTime? PhoneVerifiedAt { get; set; }

    public bool PhoneVerified { get; set; }

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;

    public DateTime? LastLogin { get; set; }

    public bool IsActive { get; set; }
        = true;

    public string? GoogleSubjectId { get; set; }

    public ICollection<ApiKeyEntity> ApiKeys { get; set; }
        = new List<ApiKeyEntity>();
}
