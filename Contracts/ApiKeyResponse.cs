namespace DataPdAI.Gateway.Contracts;

public sealed class ApiKeyResponse
{
    public Guid Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public Guid UserId { get; init; }

    public string Owner { get; init; } = string.Empty;

    public bool Enabled { get; init; }

    public DateTime CreatedAt { get; init; }

    public DateTime? LastUsedAt { get; init; }

    public DateTime? ExpiresAt { get; init; }

    public IReadOnlyList<string> AllowedModels { get; init; }
        = Array.Empty<string>();
}
