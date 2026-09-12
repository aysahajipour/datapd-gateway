using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using DataPdAI.Gateway.Interfaces;

namespace DataPdAI.Gateway.Services;

public sealed class WebPageFetcher : IWebPageFetcher
{
    private const int MaxResponseBytes = 2 * 1024 * 1024;
    private const int MaxTextChars = 12000;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<WebPageFetcher> _logger;

    public WebPageFetcher(
        IHttpClientFactory httpClientFactory,
        ILogger<WebPageFetcher> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<string?> FetchTextAsync(
        string url,
        CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return null;
        }

        if (uri.Scheme != Uri.UriSchemeHttp &&
            uri.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(uri.Host))
        {
            return null;
        }

        if (!await IsSafePublicHostAsync(uri.Host, cancellationToken))
        {
            _logger.LogWarning(
                "Blocked potentially unsafe web fetch target: {Url}",
                url);

            return null;
        }

        try
        {
            var client =
                _httpClientFactory.CreateClient("WebSearch");

            using var request =
                new HttpRequestMessage(HttpMethod.Get, uri);

            request.Headers.UserAgent.ParseAdd(
                "DataPdAI-Gateway/1.0");

            using var timeoutCts =
                CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken);

            timeoutCts.CancelAfter(
                TimeSpan.FromSeconds(10));

            using var response =
                await client.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    timeoutCts.Token);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogDebug(
                    "Web page fetch failed for {Url}. HTTP {StatusCode}.",
                    url,
                    (int)response.StatusCode);

                return null;
            }

            if (response.Content.Headers.ContentLength
                is > MaxResponseBytes)
            {
                _logger.LogDebug(
                    "Web page skipped because Content-Length is too large: {Url}",
                    url);

                return null;
            }

            await using var stream =
                await response.Content.ReadAsStreamAsync(
                    timeoutCts.Token);

            using var memory = new MemoryStream();
            var buffer = new byte[8192];
            var totalBytes = 0;

            while (true)
            {
                var read = await stream.ReadAsync(
                    buffer.AsMemory(0, buffer.Length),
                    timeoutCts.Token);

                if (read == 0)
                {
                    break;
                }

                totalBytes += read;

                if (totalBytes > MaxResponseBytes)
                {
                    _logger.LogDebug(
                        "Web page skipped because response exceeded size limit: {Url}",
                        url);

                    return null;
                }

                await memory.WriteAsync(
                    buffer.AsMemory(0, read),
                    timeoutCts.Token);
            }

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

            var html = encoding.GetString(memory.ToArray());

            return ExtractReadableText(html);
        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogDebug(
                "Web page fetch timed out for {Url}.",
                url);

            return null;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogDebug(
                ex,
                "Web page fetch failed for {Url}.",
                url);

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(
                ex,
                "Unexpected error while fetching web page {Url}.",
                url);

            return null;
        }
    }

    private static async Task<bool> IsSafePublicHostAsync(
        string host,
        CancellationToken cancellationToken)
    {
        if (IPAddress.TryParse(host, out var directIp))
        {
            return IsPublicAddress(directIp);
        }

        var normalizedHost =
            host.TrimEnd('.').ToLowerInvariant();

        if (normalizedHost is "localhost" ||
            normalizedHost.EndsWith(".localhost") ||
            normalizedHost is "local" ||
            normalizedHost.EndsWith(".local"))
        {
            return false;
        }

        try
        {
            var addresses =
                await Dns.GetHostAddressesAsync(
                    normalizedHost,
                    cancellationToken);

            if (addresses.Length == 0)
            {
                return false;
            }

            return addresses.All(IsPublicAddress);
        }
        catch
        {
            return false;
        }
    }

    private static bool IsPublicAddress(IPAddress address)
    {
        if (IPAddress.IsLoopback(address))
        {
            return false;
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var bytes = address.GetAddressBytes();

            var isPrivate =
                bytes[0] == 10 ||
                (bytes[0] == 172 &&
                 bytes[1] >= 16 &&
                 bytes[1] <= 31) ||
                (bytes[0] == 192 &&
                 bytes[1] == 168) ||
                (bytes[0] == 169 &&
                 bytes[1] == 254) ||
                bytes[0] == 127;

            if (isPrivate)
            {
                return false;
            }

            if (bytes[0] == 0)
            {
                return false;
            }

            return true;
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (address.IsIPv4MappedToIPv6)
            {
                return IsPublicAddress(
                    address.MapToIPv4());
            }

            var bytes = address.GetAddressBytes();

            var isUnspecified =
                address.Equals(IPAddress.IPv6None) ||
                address.Equals(IPAddress.IPv6Loopback);

            if (isUnspecified)
            {
                return false;
            }

            // fc00::/7 — Unique Local Address
            if ((bytes[0] & 0xFE) == 0xFC)
            {
                return false;
            }

            // fe80::/10 — Link-local
            if (bytes[0] == 0xFE &&
                (bytes[1] & 0xC0) == 0x80)
            {
                return false;
            }

            return true;
        }

        return false;
    }

    private static string? ExtractReadableText(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        var text = html;

        text = Regex.Replace(
            text,
            @"<script\b[^>]*>[\s\S]*?</script>",
            " ",
            RegexOptions.IgnoreCase);

        text = Regex.Replace(
            text,
            @"<style\b[^>]*>[\s\S]*?</style>",
            " ",
            RegexOptions.IgnoreCase);

        text = Regex.Replace(
            text,
            @"<noscript\b[^>]*>[\s\S]*?</noscript>",
            " ",
            RegexOptions.IgnoreCase);

        text = Regex.Replace(
            text,
            @"<(nav|footer|header|aside)\b[^>]*>[\s\S]*?</\1>",
            " ",
            RegexOptions.IgnoreCase);

        text = Regex.Replace(
            text,
            @"<br\s*/?>",
            "\n",
            RegexOptions.IgnoreCase);

        text = Regex.Replace(
            text,
            @"</(p|div|section|article|main|li|h[1-6])\s*>",
            "\n",
            RegexOptions.IgnoreCase);

        text = Regex.Replace(
            text,
            @"<[^>]+>",
            " ");

        text = WebUtility.HtmlDecode(text);

        text = Regex.Replace(
            text,
            @"[ \t]+",
            " ");

        text = Regex.Replace(
            text,
            @"\n\s*\n+",
            "\n");

        text = text.Trim();

        if (text.Length == 0)
        {
            return null;
        }

        if (text.Length > MaxTextChars)
        {
            text = text[..MaxTextChars];
        }

        return text;
    }
}
