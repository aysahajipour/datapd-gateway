using System.Text.Json;
using DataPdAI.Gateway.Exceptions;

namespace DataPdAI.Gateway.Models;

public sealed record WebSearchHit(string Title, string Url, string Snippet);

/// <param name="FailureCode">Set when search failed and the request opted into answering without it.</param>
public sealed record WebSearchAugmentation(int ResultCount, int ContextChars, string? FailureCode = null)
{
    public string Status => FailureCode is not null ? "unavailable" : ResultCount > 0 ? "used" : "no_results";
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

        return ReadFlag(enabled);
    }

    /// <summary>
    /// <c>{"enabled": true, "fallback": true}</c> asks the gateway to answer without web results
    /// (reporting <c>X-Web-Search: unavailable</c>) instead of failing when the search service cannot
    /// be used. Absent/false/null keeps the strict behaviour; any other shape is rejected.
    /// </summary>
    public static bool AllowsFallback(JsonElement option)
    {
        if (option.ValueKind != JsonValueKind.Object || !option.TryGetProperty("fallback", out var fallback))
            return false;

        return ReadFlag(fallback);
    }

    private static bool ReadFlag(JsonElement value) =>
        value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False or JsonValueKind.Null => false,
            _ => throw new WebSearchException(WebSearchFailure.InvalidRequest)
        };
}
