using System.Text.Json;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

public sealed class OpenAIUsageParser : IUsageParser
{
    private readonly ILogger<OpenAIUsageParser> _logger;


    public OpenAIUsageParser(
        ILogger<OpenAIUsageParser> logger)
    {
        _logger = logger;
    }



    public UsageTokenInfo Parse(
        string responseBody)
    {
        try
        {
            using var document =
                JsonDocument.Parse(responseBody);



            if (!document.RootElement.TryGetProperty(
                    "usage",
                    out var usage))
            {
                return new UsageTokenInfo();
            }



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
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed parsing OpenAI usage response");


            return new UsageTokenInfo();
        }
    }
}