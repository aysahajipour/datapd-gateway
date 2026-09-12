using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;

public sealed class WebSearchService : IWebSearchService
{
    private const int CandidateResults = 15;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly WebSearchOptions _options;
    private readonly ILogger<WebSearchService> _logger;

    public WebSearchService(
        IHttpClientFactory httpClientFactory,
        IOptions<WebSearchOptions> options,
        ILogger<WebSearchService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<WebSearchResponse> SearchAsync(
        WebSearchRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Query))
        {
            throw new ArgumentException(
                "Search query cannot be empty.",
                nameof(request));
        }

        var requestedResults =
            request.MaxResults ?? _options.MaxResults;

        requestedResults = Math.Clamp(
            requestedResults,
            1,
            _options.MaxResults);

        var candidateResults =
            Math.Max(
                requestedResults,
                CandidateResults);

        var query =
            request.Query.Trim();

        _logger.LogInformation(
            "Web search intent => Intent={Intent} Query={Query}",
            request.Intent,
            query);

        if (request.Intent == WebSearchIntent.News)
        {
            try
            {
                var bingNewsResponse =
                    await SearchBingNewsAsync(
                        query,
                        requestedResults,
                        candidateResults,
                        cancellationToken);

                if (bingNewsResponse.Results.Count >= 3)
                {
                    return bingNewsResponse;
                }

                _logger.LogWarning(
                    "Bing News returned insufficient results ({Count}). Falling back to SearXNG.",
                    bingNewsResponse.Results.Count);
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Bing News returned an unusable response. Falling back to SearXNG.");
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Bing News HTTP request failed. Falling back to SearXNG.");
            }

            _logger.LogInformation(
                "Using SearXNG fallback for NEWS query: {Query}",
                query);

            return await SearchSearxngAsync(
                query,
                requestedResults,
                candidateResults,
                cancellationToken);
        }

        _logger.LogInformation(
            "Using SearXNG for semantic web intent: {Intent} Query={Query}",
            request.Intent,
            query);

        return await SearchSearxngAsync(
            query,
            requestedResults,
            candidateResults,
            cancellationToken);
    }

    private async Task<WebSearchResponse> SearchSearxngAsync(
        string queryText,
        int requestedResults,
        int candidateResults,
        CancellationToken cancellationToken)
    {
        var baseUrl =
            _options.BaseUrl.TrimEnd('/');

        var query =
            Uri.EscapeDataString(queryText);

        // Use SearXNG's configured/default engine set.
        // Forcing Bing here produces poor results for some queries
        // (especially latest/news queries), while the default SearXNG
        // configuration can use Google CSE and other configured engines.
        var url =
            $"{baseUrl}/search?q={query}&format=json&pageno=1";

        _logger.LogInformation(
            "SearXNG request URL: {Url}",
            url);

        _logger.LogInformation(
            "SearXNG selected engine: default configured engines");

        _logger.LogInformation(
            "SearXNG candidate pool size: {CandidateResults}",
            candidateResults);

        _logger.LogInformation(
            "Final requested result count: {RequestedResults}",
            requestedResults);

        using var timeoutCts =
            CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken);

        timeoutCts.CancelAfter(
            TimeSpan.FromSeconds(
                Math.Max(
                    1,
                    _options.TimeoutSeconds)));

        var client =
            _httpClientFactory.CreateClient(
                "WebSearch");

        using var response =
            await client.GetAsync(
                url,
                HttpCompletionOption.ResponseHeadersRead,
                timeoutCts.Token);

        _logger.LogInformation(
            "SearXNG response status: {StatusCode}",
            (int)response.StatusCode);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(
                "SearXNG search failed with HTTP status {StatusCode}.",
                response.StatusCode);

            throw new HttpRequestException(
                $"Web search service returned HTTP {(int)response.StatusCode}.");
        }

        var json =
            await response.Content.ReadAsStringAsync(
                timeoutCts.Token);

        _logger.LogInformation(
            "SearXNG raw response length: {Length}",
            json.Length);

        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidOperationException(
                "Web search service returned an empty response.");
        }

        var searxResponse =
            JsonSerializer.Deserialize<SearxngResponse>(
                json);

        if (searxResponse is null)
        {
            throw new InvalidOperationException(
                "Web search service returned an invalid JSON response.");
        }

        _logger.LogInformation(
            "SearXNG deserialized query: {Query}",
            searxResponse.Query);

        _logger.LogInformation(
            "SearXNG total results returned: {Count}",
            searxResponse.Results.Count);

        var candidates =
            searxResponse.Results
                .Take(candidateResults)
                .Select(result => new WebSearchResult
                {
                    Title =
                        result.Title ??
                        string.Empty,

                    Url =
                        result.Url ??
                        string.Empty,

                    Content =
                        result.Content ??
                        string.Empty,

                    Engine =
                        string.IsNullOrWhiteSpace(result.Engine)
                            ? "bing"
                            : result.Engine
                })
                .ToList();

        LogCandidates(
            "SearXNG",
            candidates);

        return new WebSearchResponse
        {
            Query =
                searxResponse.Query ??
                queryText,

            Results = candidates
        };
    }

    private async Task<WebSearchResponse> SearchBingNewsAsync(
        string queryText,
        int requestedResults,
        int candidateResults,
        CancellationToken cancellationToken)
    {
        var encodedQuery =
            Uri.EscapeDataString(queryText);

        var url =
            "https://www.bing.com/news/infinitescrollajax" +
            $"?q={encodedQuery}" +
            "&InfiniteScroll=1" +
            "&first=1" +
            "&SFX=0" +
            "&form=PTFTNR";

        _logger.LogInformation(
            "Bing News request URL: {Url}",
            url);

        _logger.LogInformation(
            "Bing News selected because latest/news intent was detected.");

        _logger.LogInformation(
            "Bing News candidate pool size: {CandidateResults}",
            candidateResults);

        _logger.LogInformation(
            "Final requested result count: {RequestedResults}",
            requestedResults);

        using var timeoutCts =
            CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken);

        timeoutCts.CancelAfter(
            TimeSpan.FromSeconds(
                Math.Max(
                    1,
                    _options.TimeoutSeconds)));

        var client =
            _httpClientFactory.CreateClient(
                "WebSearch");

        using var request =
            new HttpRequestMessage(
                HttpMethod.Get,
                url);

        request.Headers.TryAddWithoutValidation(
            "User-Agent",
            "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 Chrome/131.0 Safari/537.36");

        request.Headers.TryAddWithoutValidation(
            "Accept",
            "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8");

        request.Headers.TryAddWithoutValidation(
            "Accept-Encoding",
            "identity");

        request.Headers.TryAddWithoutValidation(
            "Accept-Language",
            "en-US,en;q=0.9");

        using var response =
            await client.SendAsync(
                request,
                HttpCompletionOption.ResponseContentRead,
                timeoutCts.Token);

        _logger.LogInformation(
            "Bing News response status: {StatusCode}",
            (int)response.StatusCode);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(
                "Bing News search failed with HTTP status {StatusCode}.",
                response.StatusCode);

            throw new HttpRequestException(
                $"Bing News returned HTTP {(int)response.StatusCode}.");
        }

        var bodyBytes =
            await response.Content.ReadAsByteArrayAsync(
                timeoutCts.Token);

        var html = Encoding.UTF8.GetString(bodyBytes);

        _logger.LogInformation(
            "Bing News raw HTML length: {Length}",
            html.Length);

        if (string.IsNullOrWhiteSpace(html))
        {
            throw new InvalidOperationException(
                "Bing News returned an empty response.");
        }

        var candidates =
            ParseBingNewsResults(
                html,
                candidateResults);

        _logger.LogInformation(
            "Bing News parsed results: {Count}",
            candidates.Count);

        LogCandidates(
            "Bing News",
            candidates);

        return new WebSearchResponse
        {
            Query = queryText,
            Results = candidates
        };
    }

    private static List<WebSearchResult> ParseBingNewsResults(
        string html,
        int maxResults)
    {
        var results =
            new List<WebSearchResult>();

        var newsItemStartPattern =
            new Regex(
                @"<div\b[^>]*class\s*=\s*[""'][^""']*\bnewsitem\b[^""']*[""'][^>]*>",
                RegexOptions.IgnoreCase |
                RegexOptions.Compiled);

        var starts =
            newsItemStartPattern
                .Matches(html)
                .Select(match => match.Index)
                .ToList();

        for (var i = 0; i < starts.Count; i++)
        {
            if (results.Count >= maxResults)
                break;

            var blockStart = starts[i];

            var blockEnd =
                i + 1 < starts.Count
                    ? starts[i + 1]
                    : html.Length;

            var block =
                html.Substring(
                    blockStart,
                    blockEnd - blockStart);

            var titleMatch =
                Regex.Match(
                    block,
                    @"<a\b[^>]*class\s*=\s*[""'][^""']*\btitle\b[^""']*[""'][^>]*href\s*=\s*[""']([^""']+)[""'][^>]*>(.*?)</a>",
                    RegexOptions.IgnoreCase |
                    RegexOptions.Singleline);

            if (!titleMatch.Success)
            {
                titleMatch =
                    Regex.Match(
                        block,
                        @"<a\b[^>]*href\s*=\s*[""']([^""']+)[""'][^>]*class\s*=\s*[""'][^""']*\btitle\b[^""']*[""'][^>]*>(.*?)</a>",
                        RegexOptions.IgnoreCase |
                        RegexOptions.Singleline);
            }

            if (!titleMatch.Success)
                continue;

            var articleUrl =
                WebUtility.HtmlDecode(
                    titleMatch.Groups[1].Value.Trim());

            var title =
                CleanHtmlText(
                    titleMatch.Groups[2].Value);

            if (string.IsNullOrWhiteSpace(articleUrl) ||
                string.IsNullOrWhiteSpace(title))
            {
                continue;
            }

            var snippetMatch =
                Regex.Match(
                    block,
                    @"<div\b[^>]*class\s*=\s*[""'][^""']*\bsnippet\b[^""']*[""'][^>]*>(.*?)</div>",
                    RegexOptions.IgnoreCase |
                    RegexOptions.Singleline);

            var content =
                snippetMatch.Success
                    ? CleanHtmlText(
                        snippetMatch.Groups[1].Value)
                    : string.Empty;

            var author =
                ExtractAttribute(
                    block,
                    "data-author");

            var sourceText =
                ExtractSourceText(block);

            var metadata =
                string.Join(
                    " | ",
                    new[]
                    {
                        author,
                        sourceText
                    }
                    .Where(
                        value =>
                            !string.IsNullOrWhiteSpace(value))
                    .Distinct(
                        StringComparer.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(metadata))
            {
                content =
                    string.IsNullOrWhiteSpace(content)
                        ? metadata
                        : content +
                          " | " +
                          metadata;
            }

            results.Add(
                new WebSearchResult
                {
                    Title = title,
                    Url = articleUrl,
                    Content = content,
                    Engine = "bing_news"
                });
        }

        return results;
    }

    private static string ExtractAttribute(
        string html,
        string attributeName)
    {
        var pattern =
            $@"\b{Regex.Escape(attributeName)}\s*=\s*[""']([^""']*)[""']";

        var match =
            Regex.Match(
                html,
                pattern,
                RegexOptions.IgnoreCase |
                RegexOptions.Singleline);

        return match.Success
            ? CleanHtmlText(
                match.Groups[1].Value)
            : string.Empty;
    }

    private static string ExtractSourceText(
        string html)
    {
        var match =
            Regex.Match(
                html,
                @"<div\b[^>]*class\s*=\s*[""'][^""']*\bsource\b[^""']*[""'][^>]*>(.*?)</div>",
                RegexOptions.IgnoreCase |
                RegexOptions.Singleline);

        return match.Success
            ? CleanHtmlText(
                match.Groups[1].Value)
            : string.Empty;
    }

    private static string CleanHtmlText(
        string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var withoutTags =
            Regex.Replace(
                value,
                "<[^>]+>",
                " ");

        var decoded =
            WebUtility.HtmlDecode(
                withoutTags);

        return string.Join(
            " ",
            decoded.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries));
    }

    private static void LogCandidates(
        string source,
        List<WebSearchResult> candidates)
    {
        var candidateIndex = 0;

        foreach (var result in candidates)
        {
            candidateIndex++;

            Console.WriteLine(
                $"{source.ToUpperInvariant()} CANDIDATE [{candidateIndex}] => " +
                $"{result.Title} | {result.Url} | Engine={result.Engine}");
        }
    }

    private static bool HasLatestIntent(
        string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return false;

        var text =
            query.ToLowerInvariant();

        var indicators =
            new[]
            {
                "آخرین",
                "فعلی",
                "جدیدترین",
                "امروز",
                "اخبار",
                "خبرهای جدید",
                "وضعیت فعلی",
                "خبر",
                "latest",
                "current",
                "newest",
                "today",
                "recent",
                "news",
                "breaking"
            };

        return indicators.Any(
            indicator =>
                text.Contains(
                    indicator,
                    StringComparison.OrdinalIgnoreCase));
    }

    private sealed class SearxngResponse
    {
        [JsonPropertyName("query")]
        public string? Query { get; set; }

        [JsonPropertyName("results")]
        public List<SearxngResult> Results { get; set; } = [];
    }

    private sealed class SearxngResult
    {
        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("url")]
        public string? Url { get; set; }

        [JsonPropertyName("content")]
        public string? Content { get; set; }

        [JsonPropertyName("engine")]
        public string? Engine { get; set; }
    }
}
