namespace DataPdAI.Gateway.Persistence.Entities;

/// <summary>
/// Persisted JWT denylist entry. Survives container restarts via PostgreSQL.
/// </summary>
public sealed class RevokedTokenEntity
{
    /// <summary>JWT <c>jti</c> claim value.</summary>
    public string Jti { get; set; } = string.Empty;

    public Guid? UserId { get; set; }

    public DateTime RevokedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Original token expiry — rows with ExpiresAtUtc in the past can be pruned.
    /// </summary>
    public DateTime ExpiresAtUtc { get; set; }
}
