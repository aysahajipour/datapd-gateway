using System.Text.Json;
using DataPdAI.Gateway.Exceptions;

namespace DataPdAI.Gateway.Models;

public sealed record WebSearchHit(string Title, string Url, string Snippet);

public sealed record WebSearchAugmentation(int ResultCount, int ContextChars)
{
    public string Status => ResultCount > 0 ? "used" : "no_results";
}

public static class WebSearchRequestOption
{
    /// <summary>
    /// Only <c>{"enabled": true}</c> turns web search on. Absent/false/null means off;
    /// any other shape is rejected so a caller never believes search ran when it did not.
    /// Other members (e.g. a caller-supplied URL) are ignored by design.
    /// </summary>
    public static bool IsEnabled(JsonElement option)
    {
        if (option.ValueKind == JsonValueKind.Null)
            return false;

        if (option.ValueKind != JsonValueKind.Object)
            throw new WebSearchException(WebSearchFailure.InvalidRequest);

        if (!option.TryGetProperty("enabled", out var enabled))
            return false;

        return enabled.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False or JsonValueKind.Null => false,
            _ => throw new WebSearchException(WebSearchFailure.InvalidRequest)
        };
    }
}
