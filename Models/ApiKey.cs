namespace DataPdAI.Gateway.Models;

public sealed class ApiKey
{
    public Guid Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Key { get; init; } = string.Empty;

    public string Owner { get; init; } = string.Empty;

    public bool Enabled { get; set; } = true;

    public DateTime CreatedAt { get; init; }
        = DateTime.UtcNow;

    public DateTime? ExpiresAt { get; set; }

    public int RequestsPerMinute { get; set; } = 60;

    public long TokensPerMinute { get; set; } = 60000;

    public string Role { get; set; } = "Standard";

    public List<string> AllowedModels { get; init; }
        = new();
}
