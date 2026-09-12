using System.Net;
using System.Text;
using System.Text.Json;
using DataPdAI.Gateway.Interfaces;

namespace DataPdAI.Gateway.Services;

public class RequestBuilder : IRequestBuilder
{
    private readonly ILogger<RequestBuilder> _logger;

    public RequestBuilder(
        ILogger<RequestBuilder> logger)
    {
        _logger = logger;
    }

    public async Task<HttpRequestMessage> BuildAsync(
        HttpContext context,
        string targetUrl,
        string modelOverride,
        CancellationToken cancellationToken = default)
    {
        var uri = new Uri(
            $"{targetUrl.TrimEnd('/')}{context.Request.Path}{context.Request.QueryString}");

        var request = new HttpRequestMessage(
            new HttpMethod(context.Request.Method),
            uri);

        request.Version = HttpVersion.Version20;
        request.VersionPolicy =
            HttpVersionPolicy.RequestVersionOrLower;

        // ============================================================
        // BODY
        // ============================================================

        var methodHasBody =
            HttpMethods.IsPost(context.Request.Method) ||
            HttpMethods.IsPut(context.Request.Method) ||
            HttpMethods.IsPatch(context.Request.Method);

        if (methodHasBody)
        {
            context.Request.EnableBuffering();

            if (context.Request.Body.CanSeek)
            {
                context.Request.Body.Position = 0;
            }

            using var reader = new StreamReader(
                context.Request.Body,
                Encoding.UTF8,
                detectEncodingFromByteOrderMarks: false,
                leaveOpen: true);

            var body = await reader.ReadToEndAsync(
                cancellationToken);

            if (context.Request.Body.CanSeek)
            {
                context.Request.Body.Position = 0;
            }

            _logger.LogDebug(
                "Request body length {Length}",
                body.Length);

            if (string.IsNullOrWhiteSpace(body))
            {
                throw new InvalidOperationException(
                    "Request body is empty.");
            }

            // --------------------------------------------------------
            // Chat completion transformation
            // --------------------------------------------------------

            if (context.Request.Path.StartsWithSegments(
                    "/v1/chat/completions"))
            {
                body = PrepareChatCompletionRequest(
                    body,
                    modelOverride);

                _logger.LogDebug(
                    "Chat completion request prepared.");
            }

            // --------------------------------------------------------
            // ALWAYS send JSON to vLLM
            // --------------------------------------------------------

            request.Content =
                new StringContent(
                    body,
                    Encoding.UTF8,
                    "application/json");

            request.Content.Headers.ContentType =
                new System.Net.Http.Headers.MediaTypeHeaderValue(
                    "application/json");

            _logger.LogInformation(
                "UPSTREAM CONTENT TYPE => {ContentType}",
                request.Content.Headers.ContentType);

            _logger.LogInformation(
                "UPSTREAM CONTENT LENGTH => {Length}",
                request.Content.Headers.ContentLength);
        }

        // ============================================================
        // HEADERS
        // Client authentication terminates at the Gateway.
        // Never forward client credentials to vLLM.
        // ============================================================

        foreach (var header in context.Request.Headers)
        {
            if (!ShouldForwardClientHeader(header.Key))
                continue;

            request.Headers.TryAddWithoutValidation(
                header.Key,
                header.Value.ToArray());
        }

        // ------------------------------------------------------------
        // Explicit upstream Accept
        // ------------------------------------------------------------

        request.Headers.Accept.Clear();

        request.Headers.Accept.ParseAdd(
            "application/json");

        request.Headers.Accept.ParseAdd(
            "text/event-stream");

        _logger.LogInformation(
            "Proxy request created {Method} {Uri}",
            request.Method,
            request.RequestUri);

        return request;
    }

    /// <summary>
    /// Returns false for hop-by-hop headers and any client authentication
    /// credentials that must not be sent to inference upstreams.
    /// </summary>
    public static bool ShouldForwardClientHeader(string headerName)
    {
        if (string.IsNullOrWhiteSpace(headerName))
            return false;

        // Hop-by-hop / connection-specific
        if (headerName.Equals("Host", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("Connection", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("Keep-Alive", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("Proxy-Authenticate", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("Proxy-Authorization", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("TE", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("Trailer", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("Upgrade", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("Content-Length", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("Content-Type", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("Accept", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Client / Gateway authentication credentials
        if (headerName.Equals("Authorization", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("Proxy-Authorization", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("X-API-Key", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("X-Api-Key", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("Api-Key", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("API-Key", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("X-Auth-Token", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("Cookie", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private string PrepareChatCompletionRequest(
        string json,
        string modelOverride)
    {
        try
        {
            var request =
                JsonSerializer.Deserialize<
                    Dictionary<string, JsonElement>>(json)
                ?? new();

            // --------------------------------------------------------
            // Disable Qwen thinking
            // --------------------------------------------------------

            var thinkingSettings =
                new Dictionary<string, JsonElement>
                {
                    ["enable_thinking"] =
                        JsonDocument.Parse("false")
                            .RootElement
                };

            request["chat_template_kwargs"] =
                JsonDocument.Parse(
                    JsonSerializer.Serialize(
                        thinkingSettings))
                .RootElement;

            // --------------------------------------------------------
            // Force model from ModelRouter
            // --------------------------------------------------------

            if (!string.IsNullOrWhiteSpace(modelOverride))
            {
                request["model"] =
                    JsonDocument.Parse(
                        JsonSerializer.Serialize(
                            modelOverride))
                        .RootElement;

                _logger.LogInformation(
                    "Model rewritten => {Model}",
                    modelOverride);
            }

            if (request.TryGetValue("messages", out var messagesElement) &&
                messagesElement.ValueKind == JsonValueKind.Array)
            {
                var messages =
                    messagesElement.EnumerateArray().ToList();

                _logger.LogWarning(
                    "UPSTREAM CHAT DEBUG => MessagesCount={Count}",
                    messages.Count);

                for (var i = 0; i < messages.Count; i++)
                {
                    var role =
                        messages[i].TryGetProperty("role", out var roleElement)
                            ? roleElement.GetString()
                            : null;

                    var content =
                        messages[i].TryGetProperty("content", out var contentElement)
                            ? contentElement.GetString()
                            : null;

                    _logger.LogWarning(
                        "UPSTREAM CHAT MESSAGE => Index={Index} Role={Role} ContentLength={Length} ContentPreview={Preview}",
                        i,
                        role,
                        content?.Length ?? 0,
                        string.IsNullOrWhiteSpace(content)
                            ? ""
                            : content[..Math.Min(content.Length, 300)]);
                }
            }

            var result =
                JsonSerializer.Serialize(request);

            _logger.LogInformation(
                "Chat completion request prepared successfully.");

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to transform OpenAI request body");

            return json;
        }
    }
}
