namespace DataPdAI.Gateway.Contracts;

public sealed class CreateApiKeyResponse
{
    public Guid Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public Guid UserId { get; init; }

    public string Owner { get; init; } = string.Empty;

    /// <summary>
    /// Plaintext API key. Returned only once on creation.
    /// </summary>
    public string ApiKey { get; init; } = string.Empty;

    public bool Enabled { get; init; }

    public DateTime CreatedAt { get; init; }

    public DateTime? ExpiresAt { get; init; }

    public IReadOnlyList<string> AllowedModels { get; init; }
        = Array.Empty<string>();
}
