using System.Text.Json;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

public sealed class OpenAIUsageParser : IUsageParser
{
    public UsageTokenInfo Parse(string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
            return new UsageTokenInfo();


        try
        {
            // Normal JSON response
            using var json = JsonDocument.Parse(responseBody);


            if (json.RootElement.TryGetProperty(
                    "usage",
                    out var usage))
            {
                return ExtractUsage(usage);
            }


            return new UsageTokenInfo();
        }
        catch
        {
            return new UsageTokenInfo();
        }
    }



    private static UsageTokenInfo ExtractUsage(
        JsonElement usage)
    {
        return new UsageTokenInfo
        {
            PromptTokens =
                usage.TryGetProperty(
                    "prompt_tokens",
                    out var prompt)
                ? prompt.GetInt32()
                : 0,


            CompletionTokens =
                usage.TryGetProperty(
                    "completion_tokens",
                    out var completion)
                ? completion.GetInt32()
                : 0,


            TotalTokens =
                usage.TryGetProperty(
                    "total_tokens",
                    out var total)
                ? total.GetInt32()
                : 0
        };
    }
}
