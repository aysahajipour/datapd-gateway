using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Exceptions;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;

public sealed class WebSearchClient : IWebSearchClient
{
    public const string SearchPath = "api/websearch";

    public const int MaxResponseBytes = 256 * 1024;

    private readonly HttpClient _httpClient;
    private readonly IOptions<WebSearchOptions> _options;
    private readonly ILogger<WebSearchClient> _logger;

    public WebSearchClient(
        HttpClient httpClient,
        IOptions<WebSearchOptions> options,
        ILogger<WebSearchClient> logger)
    {
        _httpClient = httpClient;
        _options = options;
        _logger = logger;
    }

    public async Task<IReadOnlyList<WebSearchHit>> SearchAsync(
        string query,
        CancellationToken cancellationToken)
    {
        var options = _options.Value;

        if (!options.Enabled || !options.TryGetBaseUri(out var baseUri))
            throw new WebSearchException(WebSearchFailure.Disabled);

        var requestUri = BuildRequestUri(baseUri, query);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(options.EffectiveTimeoutSeconds));

        using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
        request.Headers.TryAddWithoutValidation(options.AuthHeaderName, options.InternalSecret);
        request.Headers.Accept.ParseAdd("application/json");

        var stopwatch = Stopwatch.StartNew();

        try
        {
            using var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                timeoutCts.Token);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                _logger.LogWarning("WebSearch rejected gateway credentials Status={Status}", (int)response.StatusCode);
                throw new WebSearchException(WebSearchFailure.AuthFailed);
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("WebSearch returned Status={Status}", (int)response.StatusCode);
                throw new WebSearchException(WebSearchFailure.UpstreamError);
            }

            var body = await ReadBoundedAsync(response.Content, timeoutCts.Token);

            var hits = WebSearchResponseParser.Parse(
                body,
                options.EffectiveMaxResults,
                options.EffectiveMaxSnippetChars);

            _logger.LogInformation(
                "WebSearch completed Results={Results} ElapsedMs={ElapsedMs}",
                hits.Count,
                stopwatch.ElapsedMilliseconds);

            return hits;
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("WebSearch timed out after {ElapsedMs}ms", stopwatch.ElapsedMilliseconds);
            throw new WebSearchException(WebSearchFailure.Timeout, ex);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning("WebSearch unreachable Error={Error}", ex.HttpRequestError);
            throw new WebSearchException(WebSearchFailure.Unavailable, ex);
        }
        catch (IOException ex)
        {
            _logger.LogWarning("WebSearch connection dropped Error={Error}", ex.GetType().Name);
            throw new WebSearchException(WebSearchFailure.Unavailable, ex);
        }
    }

    internal static Uri BuildRequestUri(Uri baseUri, string query)
    {
        var root = baseUri.AbsoluteUri.EndsWith('/') ? baseUri : new Uri(baseUri.AbsoluteUri + "/");

        return new Uri(root, $"{SearchPath}?q={Uri.EscapeDataString(query)}");
    }

    private static async Task<string> ReadBoundedAsync(HttpContent content, CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength > MaxResponseBytes)
            throw new WebSearchException(WebSearchFailure.InvalidResponse);

        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];

        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxResponseBytes)
                throw new WebSearchException(WebSearchFailure.InvalidResponse);

            buffer.Write(chunk, 0, read);
        }

        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }
}

/// <summary>
/// Validates the WebSearch contract <c>{ success, query, results: [{ title, url, content, engine }], error }</c>
/// and reduces it to bounded, prompt-safe hits.
/// </summary>
public static class WebSearchResponseParser
{
    private const int MaxTitleChars = 200;
    private const int MaxUrlChars = 2048;

    public static IReadOnlyList<WebSearchHit> Parse(string body, int maxResults, int maxSnippetChars)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException ex)
        {
            throw new WebSearchException(WebSearchFailure.InvalidResponse, ex);
        }

        using (document)
        {
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("success", out var success) ||
                success.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                throw new WebSearchException(WebSearchFailure.InvalidResponse);
            }

            if (success.ValueKind == JsonValueKind.False)
                throw new WebSearchException(WebSearchFailure.UpstreamError);

            if (!root.TryGetProperty("results", out var results) ||
                results.ValueKind != JsonValueKind.Array)
            {
                throw new WebSearchException(WebSearchFailure.InvalidResponse);
            }

            var hits = new List<WebSearchHit>(maxResults);
            var seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in results.EnumerateArray())
            {
                if (hits.Count >= maxResults)
                    break;

                if (item.ValueKind != JsonValueKind.Object)
                    continue;

                var url = NormalizeUrl(GetString(item, "url"));
                if (url is null || !seenUrls.Add(url))
                    continue;

                var title = SanitizeText(GetString(item, "title"), MaxTitleChars);
                var snippet = SanitizeText(GetString(item, "content"), maxSnippetChars);

                if (title.Length == 0 && snippet.Length == 0)
                    continue;

                hits.Add(new WebSearchHit(title.Length == 0 ? url : title, url, snippet));
            }

            return hits;
        }
    }

    internal static string SanitizeText(string? value, int maxChars)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var builder = new StringBuilder(Math.Min(value.Length, maxChars + 1));
        var pendingSpace = false;

        foreach (var c in value)
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            // Angle brackets are replaced so snippets cannot close or forge the context delimiters.
            builder.Append(c switch
            {
                '<' => '‹',
                '>' => '›',
                _ => c
            });

            if (builder.Length > maxChars)
                break;
        }

        if (builder.Length <= maxChars)
            return builder.ToString();

        return builder.ToString(0, maxChars - 1).TrimEnd() + "…";
    }

    private static string? NormalizeUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaxUrlChars)
            return null;

        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri))
            return null;

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            return null;

        if (!string.IsNullOrEmpty(uri.UserInfo))
            return null;

        return uri.AbsoluteUri;
    }

    private static string? GetString(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
