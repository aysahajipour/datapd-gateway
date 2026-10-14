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

            _logger.LogInformation(
                "REQUEST BODY LENGTH => {Length}",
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

                _logger.LogInformation(
                    "Chat completion prepared Model={Model} BodyLength={Length} RequestId={RequestId}",
                    modelOverride,
                    body.Length,
                    context.TraceIdentifier);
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
        // ============================================================

        foreach (var header in context.Request.Headers)
        {
            if (IsHopByHopOrSensitive(header.Key))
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

            _logger.LogInformation(
                "TOKEN LIMIT DEBUG => Model={Model} max_tokens={MaxTokens} max_completion_tokens={MaxCompletionTokens}",
                modelOverride,
                request.TryGetValue("max_tokens", out var debugMaxTokens)
                    ? debugMaxTokens.ToString()
                    : "<missing>",
                request.TryGetValue("max_completion_tokens", out var debugMaxCompletionTokens)
                    ? debugMaxCompletionTokens.ToString()
                    : "<missing>");

            // Qwen-only: disable thinking mode when the routed model is Qwen.
            if (!string.IsNullOrWhiteSpace(modelOverride) &&
                modelOverride.Contains("qwen", StringComparison.OrdinalIgnoreCase))
            {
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

                // Qwen3-14B: use the configured 7000-token output ceiling
                // when the client did not explicitly provide either
                // max_tokens or max_completion_tokens.
                if (modelOverride.Equals(
                        "Qwen/Qwen3-14B-AWQ",
                        StringComparison.OrdinalIgnoreCase) &&
                    (!request.TryGetValue("max_tokens", out var maxTokens) ||
                     maxTokens.ValueKind == JsonValueKind.Null) &&
                    (!request.TryGetValue("max_completion_tokens", out var maxCompletionTokens) ||
                     maxCompletionTokens.ValueKind == JsonValueKind.Null))
                {
                    request["max_tokens"] =
                        JsonDocument.Parse("7000")
                            .RootElement;

                    _logger.LogInformation(
                        "Qwen3-14B output limit applied => max_tokens=7000");
                }
            }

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

    private static bool IsHopByHopOrSensitive(string header)
    {
        return header.Equals("Host", StringComparison.OrdinalIgnoreCase)
            || header.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)
            || header.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase)
            || header.Equals("Content-Type", StringComparison.OrdinalIgnoreCase)
            || header.Equals("Accept", StringComparison.OrdinalIgnoreCase)
            || header.Equals("Authorization", StringComparison.OrdinalIgnoreCase)
            || header.Equals("Cookie", StringComparison.OrdinalIgnoreCase)
            || header.Equals("X-API-Key", StringComparison.OrdinalIgnoreCase)
            || header.Equals("Proxy-Authorization", StringComparison.OrdinalIgnoreCase);
    }
}
