namespace DataPdAI.Gateway.Models;

public sealed class UsageRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public DateTime Timestamp { get; init; }
        = DateTime.UtcNow;

    public string ApiKey { get; init; } = string.Empty;

    public string Model { get; init; } = string.Empty;

    public string Endpoint { get; init; } = string.Empty;

    public int PromptTokens { get; init; }

    public int CompletionTokens { get; init; }

    public int TotalTokens { get; init; }

    public double LatencyMs { get; init; }

    public int StatusCode { get; init; }

    public string Node { get; init; } = string.Empty;
}