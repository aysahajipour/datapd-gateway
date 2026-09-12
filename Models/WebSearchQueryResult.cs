namespace DataPdAI.Gateway.Models;

public sealed class WebSearchQueryResult
{
    public string Query { get; init; } = string.Empty;

    public double Confidence { get; init; }

    public bool UsedFallback { get; init; }
}
