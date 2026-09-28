namespace DataPdAI.Gateway.Configuration;

public sealed class WebSearchOptions
{
    public const string SectionName = "WebSearch";

    public const string DefaultAuthHeaderName = "X-Internal-Secret";

    /// <summary>
    /// Master switch. When false the gateway never contacts the WebSearch service and
    /// requests that explicitly ask for web search receive 503 web_search_disabled.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Internal WebSearch service root, e.g. http://datapdai-websearch:5070.
    /// This is the only host the gateway will ever call for web search.
    /// </summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// Shared secret sent in <see cref="AuthHeaderName"/>. Supply via env WebSearch__InternalSecret.
    /// </summary>
    public string InternalSecret { get; set; } = string.Empty;

    public string AuthHeaderName { get; set; } = DefaultAuthHeaderName;

    public int TimeoutSeconds { get; set; } = 10;

    public int MaxResults { get; set; } = 5;

    public int MaxSnippetChars { get; set; } = 500;

    public int MaxContextChars { get; set; } = 4000;

    public int MaxQueryChars { get; set; } = 300;

    public int EffectiveTimeoutSeconds => Math.Clamp(TimeoutSeconds, 1, 30);

    public int EffectiveMaxResults => Math.Clamp(MaxResults, 1, 10);

    public int EffectiveMaxSnippetChars => Math.Clamp(MaxSnippetChars, 50, 2000);

    public int EffectiveMaxContextChars => Math.Clamp(MaxContextChars, 500, 20000);

    public int EffectiveMaxQueryChars => Math.Clamp(MaxQueryChars, 16, 1000);

    /// <summary>
    /// Fails fast on an enabled-but-incomplete configuration. Messages name keys only, never values.
    /// </summary>
    public void Validate()
    {
        if (!Enabled)
            return;

        if (!TryGetBaseUri(out _))
        {
            throw new InvalidOperationException(
                "WebSearch:Enabled=true requires WebSearch:BaseUrl to be an absolute http(s) URL without credentials, query or fragment.");
        }

        if (string.IsNullOrWhiteSpace(InternalSecret))
        {
            throw new InvalidOperationException(
                "WebSearch:Enabled=true requires WebSearch:InternalSecret (use env WebSearch__InternalSecret).");
        }

        if (string.IsNullOrWhiteSpace(AuthHeaderName) ||
            !AuthHeaderName.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'))
        {
            throw new InvalidOperationException(
                "WebSearch:AuthHeaderName must be a non-empty HTTP header name (letters, digits and '-').");
        }
    }

    public bool TryGetBaseUri(out Uri baseUri)
    {
        baseUri = null!;

        if (!Uri.TryCreate(BaseUrl?.Trim(), UriKind.Absolute, out var parsed))
            return false;

        if (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps)
            return false;

        if (!string.IsNullOrEmpty(parsed.UserInfo) ||
            !string.IsNullOrEmpty(parsed.Query) ||
            !string.IsNullOrEmpty(parsed.Fragment))
        {
            return false;
        }

        baseUri = parsed;
        return true;
    }
}
