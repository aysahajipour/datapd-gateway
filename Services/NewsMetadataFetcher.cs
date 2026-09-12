using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DataPdAI.Gateway.Services;

public sealed class NewsMetadataFetcher
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<NewsMetadataFetcher> _logger;

    public NewsMetadataFetcher(
        IHttpClientFactory httpClientFactory,
        ILogger<NewsMetadataFetcher> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<Dictionary<string, DateTimeOffset?>> FetchPublishedDatesAsync(
        string url,
        CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<string, DateTimeOffset?>(
            StringComparer.OrdinalIgnoreCase);

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp &&
             uri.Scheme != Uri.UriSchemeHttps))
        {
            return result;
        }

        try
        {
            var client = _httpClientFactory.CreateClient("WebSearch");

            using var timeoutCts =
                CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken);

            timeoutCts.CancelAfter(TimeSpan.FromSeconds(10));

            using var request =
                new HttpRequestMessage(HttpMethod.Get, uri);

            request.Headers.UserAgent.ParseAdd(
                "DataPdAI-Gateway/1.0");

            using var response =
                await client.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    timeoutCts.Token);

            if (!response.IsSuccessStatusCode)
                return result;

            var contentType =
                response.Content.Headers.ContentType?.MediaType
                ?? string.Empty;

            var bytes =
                await response.Content.ReadAsByteArrayAsync(
                    timeoutCts.Token);

            var charset =
                response.Content.Headers.ContentType?.CharSet;

            Encoding encoding;

            try
            {
                encoding = string.IsNullOrWhiteSpace(charset)
                    ? Encoding.UTF8
                    : Encoding.GetEncoding(charset.Trim('"'));
            }
            catch
            {
                encoding = Encoding.UTF8;
            }

            var content = encoding.GetString(bytes);

            if (contentType.Contains("rss", StringComparison.OrdinalIgnoreCase) ||
                contentType.Contains("atom", StringComparison.OrdinalIgnoreCase) ||
                LooksLikeFeed(content))
            {
                ExtractFeedDates(content, result);
            }

            if (result.Count == 0)
            {
                ExtractJsonLdDates(content, result);
            }

            if (result.Count == 0)
            {
                await FetchDiscoveredFeedDatesAsync(
                    content,
                    uri,
                    client,
                    timeoutCts.Token,
                    result);
            }

            _logger.LogInformation(
                "NEWS METADATA FETCH => Url={Url} DatesFound={Count}",
                url,
                result.Count);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(
                ex,
                "NEWS METADATA FETCH FAILED => Url={Url}",
                url);

            return result;
        }
    }

    private static async Task FetchDiscoveredFeedDatesAsync(
        string html,
        Uri baseUri,
        HttpClient client,
        CancellationToken cancellationToken,
        Dictionary<string, DateTimeOffset?> result)
    {
        if (string.IsNullOrWhiteSpace(html) ||
            result.Count > 0)
        {
            return;
        }

        foreach (Match linkMatch in Regex.Matches(
                     html,
                     @"<link\b[^>]*>",
                     RegexOptions.IgnoreCase))
        {
            var tag = linkMatch.Value;

            var relMatch = Regex.Match(
                tag,
                @"\brel\s*=\s*[""'](?<value>[^""']+)[""']",
                RegexOptions.IgnoreCase);

            var typeMatch = Regex.Match(
                tag,
                @"\btype\s*=\s*[""'](?<value>[^""']+)[""']",
                RegexOptions.IgnoreCase);

            var hrefMatch = Regex.Match(
                tag,
                @"\bhref\s*=\s*[""'](?<value>[^""']+)[""']",
                RegexOptions.IgnoreCase);

            if (!relMatch.Success ||
                !hrefMatch.Success)
            {
                continue;
            }

            var rel = relMatch.Groups["value"].Value;
            var type = typeMatch.Success
                ? typeMatch.Groups["value"].Value
                : string.Empty;

            var isAlternate =
                Regex.Split(rel, @"\s+")
                    .Any(x =>
                        x.Equals(
                            "alternate",
                            StringComparison.OrdinalIgnoreCase));

            var href = WebUtility.HtmlDecode(
                hrefMatch.Groups["value"].Value).Trim();

            var isFeedType =
                type.Contains("rss", StringComparison.OrdinalIgnoreCase) ||
                type.Contains("atom", StringComparison.OrdinalIgnoreCase) ||
                href.Contains("feed", StringComparison.OrdinalIgnoreCase);

            if (!isAlternate || !isFeedType)
                continue;

            if (!Uri.TryCreate(
                    baseUri,
                    href,
                    out var feedUri))
            {
                continue;
            }

            if (feedUri.Scheme != Uri.UriSchemeHttp &&
                feedUri.Scheme != Uri.UriSchemeHttps)
            {
                continue;
            }

            try
            {
                using var request =
                    new HttpRequestMessage(
                        HttpMethod.Get,
                        feedUri);

                request.Headers.UserAgent.ParseAdd(
                    "DataPdAI-Gateway/1.0");

                using var response =
                    await client.SendAsync(
                        request,
                        HttpCompletionOption.ResponseHeadersRead,
                        cancellationToken);

                if (!response.IsSuccessStatusCode)
                    continue;

                var bytes =
                    await response.Content.ReadAsByteArrayAsync(
                        cancellationToken);

                var charset =
                    response.Content.Headers.ContentType?.CharSet;

                Encoding encoding;

                try
                {
                    encoding = string.IsNullOrWhiteSpace(charset)
                        ? Encoding.UTF8
                        : Encoding.GetEncoding(
                            charset.Trim('"'));
                }
                catch
                {
                    encoding = Encoding.UTF8;
                }

                var feedContent =
                    encoding.GetString(bytes);

                ExtractFeedDates(
                    feedContent,
                    result);

                if (result.Count > 0)
                {
                    return;
                }
            }
            catch
            {
                // Try the next discovered feed candidate.
            }
        }
    }

    private static bool LooksLikeFeed(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return false;

        var trimmed = content.TrimStart();

        return trimmed.StartsWith("<rss", StringComparison.OrdinalIgnoreCase) ||
               trimmed.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase) &&
               trimmed.Contains("<item", StringComparison.OrdinalIgnoreCase) ||
               trimmed.StartsWith("<feed", StringComparison.OrdinalIgnoreCase);
    }

    private static void ExtractFeedDates(
        string content,
        Dictionary<string, DateTimeOffset?> result)
    {
        var itemPattern =
            @"<item\b[^>]*>(?<item>[\s\S]*?)</item>";

        foreach (Match itemMatch in Regex.Matches(
                     content,
                     itemPattern,
                     RegexOptions.IgnoreCase))
        {
            var item = itemMatch.Groups["item"].Value;

            var title =
                ExtractXmlValue(item, "title");

            var link =
                ExtractXmlValue(item, "link");

            var pubDate =
                ExtractXmlValue(item, "pubDate");

            if (string.IsNullOrWhiteSpace(title) ||
                string.IsNullOrWhiteSpace(pubDate))
            {
                continue;
            }

            if (!DateTimeOffset.TryParse(
                    WebUtility.HtmlDecode(pubDate).Trim(),
                    out var publishedAt))
            {
                continue;
            }

            var key =
                NormalizeTitle(title);

            if (!string.IsNullOrWhiteSpace(key))
                result[key] = publishedAt;

            if (!string.IsNullOrWhiteSpace(link))
                result[link.Trim()] = publishedAt;
        }
    }

    private static string? ExtractXmlValue(
        string content,
        string element)
    {
        var match =
            Regex.Match(
                content,
                $@"<{element}\b[^>]*>(?<value>[\s\S]*?)</{element}>",
                RegexOptions.IgnoreCase);

        if (!match.Success)
            return null;

        return WebUtility.HtmlDecode(
            Regex.Replace(
                match.Groups["value"].Value,
                "<!\\[CDATA\\[(.*?)\\]\\]>",
                "$1",
                RegexOptions.Singleline))
            .Trim();
    }

    private static void ExtractJsonLdDates(
        string html,
        Dictionary<string, DateTimeOffset?> result)
    {
        if (string.IsNullOrWhiteSpace(html))
            return;

        foreach (Match scriptMatch in Regex.Matches(
                     html,
                     @"<script\b[^>]*type\s*=\s*[""']application/ld\+json[""'][^>]*>(?<json>[\s\S]*?)</script>",
                     RegexOptions.IgnoreCase))
        {
            var json =
                WebUtility.HtmlDecode(
                    scriptMatch.Groups["json"].Value).Trim();

            if (string.IsNullOrWhiteSpace(json))
                continue;

            try
            {
                using var document =
                    JsonDocument.Parse(json);

                ExtractJsonLdElement(
                    document.RootElement,
                    result);
            }
            catch (JsonException)
            {
                // Some sites contain multiple/invalid JSON-LD blocks.
                // Ignore only this block and continue.
            }
        }
    }

    private static void ExtractJsonLdElement(
        JsonElement element,
        Dictionary<string, DateTimeOffset?> result)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in element.EnumerateArray())
                ExtractJsonLdElement(child, result);

            return;
        }

        if (element.ValueKind != JsonValueKind.Object)
            return;

        if (element.TryGetProperty(
                "@graph",
                out var graph))
        {
            ExtractJsonLdElement(graph, result);
        }

        var type =
            GetStringProperty(element, "@type");

        if (type is not null &&
            (type.Contains("Article", StringComparison.OrdinalIgnoreCase) ||
             type.Contains("NewsArticle", StringComparison.OrdinalIgnoreCase)))
        {
            var headline =
                GetStringProperty(element, "headline");

            var url =
                GetStringProperty(element, "url");

            var published =
                GetStringProperty(element, "datePublished");

            if (!string.IsNullOrWhiteSpace(published) &&
                DateTimeOffset.TryParse(
                    published,
                    out var publishedAt))
            {
                if (!string.IsNullOrWhiteSpace(headline))
                {
                    result[NormalizeTitle(headline)] =
                        publishedAt;
                }

                if (!string.IsNullOrWhiteSpace(url))
                {
                    result[url.Trim()] =
                        publishedAt;
                }
            }
        }

        foreach (var property in element.EnumerateObject())
        {
            if (property.NameEquals("@graph"))
                continue;

            if (property.Value.ValueKind == JsonValueKind.Object ||
                property.Value.ValueKind == JsonValueKind.Array)
            {
                ExtractJsonLdElement(
                    property.Value,
                    result);
            }
        }
    }

    private static string? GetStringProperty(
        JsonElement element,
        string propertyName)
    {
        if (!element.TryGetProperty(
                propertyName,
                out var property))
        {
            return null;
        }

        return property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    private static string NormalizeTitle(string value)
    {
        return Regex.Replace(
                WebUtility.HtmlDecode(value ?? string.Empty),
                @"\s+",
                " ")
            .Trim()
            .ToLowerInvariant();
    }
}
