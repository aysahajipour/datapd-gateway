using System.Text.Json;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

/// <summary>
/// Parses OpenAI-compatible SSE <c>data:</c> payloads for usage without buffering the full stream.
/// </summary>
public sealed class StreamUsageExtractor : IStreamUsageExtractor
{
    public UsageTokenInfo? TryParseChunk(string chunk)
    {
        if (string.IsNullOrWhiteSpace(chunk))
            return null;

        var payload = chunk.Trim();
        if (payload.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            payload = payload["data:".Length..].Trim();

        if (payload.Length == 0 ||
            payload.Equals("[DONE]", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            using var json = JsonDocument.Parse(payload);
            if (!json.RootElement.TryGetProperty("usage", out var usage) ||
                usage.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var prompt = ReadInt(usage, "prompt_tokens");
            var completion = ReadInt(usage, "completion_tokens");
            var total = ReadInt(usage, "total_tokens");
            if (total == 0)
                total = prompt + completion;

            if (prompt == 0 && completion == 0 && total == 0)
                return null;

            return new UsageTokenInfo
            {
                PromptTokens = prompt,
                CompletionTokens = completion,
                TotalTokens = total
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static int ReadInt(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var el))
            return 0;

        return el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var value)
            ? value
            : 0;
    }
}
