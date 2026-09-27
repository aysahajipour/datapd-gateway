namespace DataPdAI.Gateway.Contracts;

public sealed class CreateApiKeyResponse
{
    public Guid Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Owner { get; init; } = string.Empty;

    public string ApiKey { get; init; } = string.Empty;

    public string Role { get; init; } = string.Empty;

    public bool Enabled { get; init; }

    public DateTime CreatedAt { get; init; }

    public DateTime? ExpiresAt { get; init; }

    public int RequestsPerMinute { get; init; }

    public int TokensPerMinute { get; init; }

    public IReadOnlyList<string> AllowedModels { get; init; }
        = Array.Empty<string>();
}