namespace DataPdAI.Gateway.Models;

public sealed class UsageTokenInfo
{
    public int PromptTokens { get; init; }

    public int CompletionTokens { get; init; }

    public int TotalTokens { get; init; }
}
