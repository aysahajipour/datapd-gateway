namespace DataPdAI.Gateway.Persistence.Entities;

public sealed class UsageRecordEntity
{
    public Guid Id { get; set; }

    public DateTime Timestamp { get; set; }

    public Guid ApiKeyId { get; set; }

    public ApiKeyEntity ApiKey { get; set; }
        = null!;


    public string Model { get; set; } = string.Empty;

    public string Endpoint { get; set; } = string.Empty;

    public int PromptTokens { get; set; }

    public int CompletionTokens { get; set; }

    public int TotalTokens { get; set; }

    public double LatencyMs { get; set; }

    public int StatusCode { get; set; }

    public string Node { get; set; } = string.Empty;
}