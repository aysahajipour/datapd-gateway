namespace DataPdAI.Gateway.Persistence.Entities;

public sealed class OtpChallengeEntity
{
    public Guid Id { get; set; }

    public Guid? UserId { get; set; }

    public UserEntity? User { get; set; }

    /// <summary>
    /// Registration | PhoneVerification | LinkPhone | PasswordReset | LoginVerification.
    /// </summary>
    public string Purpose { get; set; } = string.Empty;

    /// <summary>
    /// Normalized destination (phone digits). Never stores the OTP plaintext.
    /// </summary>
    public string Destination { get; set; } = string.Empty;

    /// <summary>SHA-256 hex of the OTP code.</summary>
    public string CodeHash { get; set; } = string.Empty;

    public int AttemptCount { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime ExpiresAt { get; set; }

    public DateTime? ConsumedAt { get; set; }

    public DateTime? LastSentAt { get; set; }
}
