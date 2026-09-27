namespace DataPdAI.Gateway.Persistence.Entities;

/// <summary>
/// Short-lived, single-use proof that a Google identity was verified but still owes a phone number.
/// Issued instead of an access JWT so an unverified Google account cannot reach the API.
/// Persisted (never in-memory) so it survives restarts and works behind multiple replicas.
/// </summary>
public sealed class PhoneLinkTicketEntity
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public UserEntity? User { get; set; }

    /// <summary>SHA-256 hex of the opaque link token. The plaintext is returned once to the caller.</summary>
    public string TokenHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime ExpiresAt { get; set; }

    public DateTime? ConsumedAt { get; set; }
}
