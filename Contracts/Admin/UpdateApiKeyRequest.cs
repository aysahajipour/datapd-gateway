namespace DataPdAI.Gateway.Contracts.Admin;

public sealed class UpdateApiKeyRequest
{
    public string? Name { get; set; }

    public bool? IsActive { get; set; }

    public DateTime? ExpiresAt { get; set; }

    /// <summary>
    /// When set (including empty list), replaces allowed models.
    /// When null, allowed models are left unchanged.
    /// </summary>
    public List<string>? AllowedModels { get; set; }

    /// <summary>
    /// When true, clears ExpiresAt (no expiration).
    /// </summary>
    public bool ClearExpiration { get; set; }
}
