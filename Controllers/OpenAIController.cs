using DataPdAI.Gateway.Services;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DataPdAI.Gateway.Exceptions;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using Microsoft.AspNetCore.Mvc;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Route("v1")]
public class OpenAIController : ControllerBase
{
    private readonly IGatewayService _gatewayService;
    private readonly ILogger<OpenAIController> _logger;
    private readonly IStreamProcessor _streamProcessor;
    private readonly IWebSearchOrchestrator _webSearchOrchestrator;
    private readonly WebSearchDecisionService _webSearchDecisionService;

    public OpenAIController(
        IGatewayService gatewayService,
        ILogger<OpenAIController> logger,
        IStreamProcessor streamProcessor,
        IWebSearchOrchestrator webSearchOrchestrator,
        WebSearchDecisionService webSearchDecisionService)
    {
        _gatewayService = gatewayService;
        _logger = logger;
        _streamProcessor = streamProcessor;
        _webSearchOrchestrator = webSearchOrchestrator;
        _webSearchDecisionService = webSearchDecisionService;
    }

    [HttpPost("chat/completions")]
    [Produces("application/json", "text/event-stream")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(
        typeof(OpenAIErrorResponse),
        StatusCodes.Status400BadRequest)]
    [ProducesResponseType(
        typeof(OpenAIErrorResponse),
        StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(
        typeof(OpenAIErrorResponse),
        StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ChatCompletions(
        [FromBody] OpenAIChatRequest request,
        CancellationToken cancellationToken)
    {
        HttpContext.Items["Model"] = request.Model;

        HttpResponseMessage? upstream = null;

        try
        {
            var shouldSearchWeb =
                await _webSearchDecisionService.ShouldSearchAsync(
                    request,
                    cancellationToken);

            request.WebSearch = shouldSearchWeb;

            _logger.LogInformation(
                "AUTO WEB SEARCH DECISION => {Decision}",
                shouldSearchWeb ? "WEB" : "LOCAL");

            var webSearchResponse =
                await _webSearchOrchestrator.ApplyAsync(
                    request,
                    cancellationToken);

            // Web search is handled entirely by the gateway.
            // Never forward the control flag to upstream vLLM.
            request.WebSearch = false;

            var rebuiltBody =
                JsonSerializer.Serialize(
                    request,
                    new JsonSerializerOptions
                    {
                        PropertyNamingPolicy =
                            JsonNamingPolicy.CamelCase,

                        DefaultIgnoreCondition =
                            System.Text.Json.Serialization
                                .JsonIgnoreCondition.WhenWritingNull
                    });

            _logger.LogDebug(
                "Rebuilt chat request body for model {Model} ({Length} bytes).",
                request.Model,
                rebuiltBody.Length);

            var bodyBytes =
                Encoding.UTF8.GetBytes(rebuiltBody);

            Request.Body =
                new MemoryStream(bodyBytes);

            Request.ContentLength =
                bodyBytes.Length;

            Request.ContentType =
                "application/json";

            Request.Body.Position = 0;

            _logger.LogDebug(
                "REQUEST BODY RESTORED => {Length} bytes",
                bodyBytes.Length);

            upstream =
                await _gatewayService.ForwardAsync(
                    HttpContext,
                    cancellationToken);

            Response.StatusCode =
                (int)upstream.StatusCode;

            var contentType =
                upstream.Content.Headers.ContentType?.ToString();

            if (!string.IsNullOrWhiteSpace(contentType))
            {
                Response.ContentType =
                    contentType;
            }

            if (contentType != null &&
                contentType.Contains(
                    "text/event-stream",
                    StringComparison.OrdinalIgnoreCase))
            {
                // Streaming path remains unchanged.
                CopyHeaders(upstream);

                Response.Headers.Append(
                    "Cache-Control",
                    "no-cache");

                Response.Headers.Append(
                    "X-Accel-Buffering",
                    "no");

                await Response.StartAsync(
                    cancellationToken);

                await using var upstreamStream =
                    await upstream.Content.ReadAsStreamAsync(
                        cancellationToken);

                await _streamProcessor.ProcessAsync(
                    upstreamStream,
                    Response.Body,
                    cancellationToken);

                await Response.Body.FlushAsync(
                    cancellationToken);

                return new EmptyResult();
            }

            // Non-streaming JSON response.
            var upstreamBody =
                await upstream.Content.ReadAsStringAsync(
                    cancellationToken);

            if (webSearchResponse != null &&
                webSearchResponse.Results.Count > 0)
            {
                upstreamBody =
                    AddWebSearchSources(
                        upstreamBody,
                        webSearchResponse);
            }

            CopyHeaders(
                upstream,
                removeContentLength: true);

            Response.Headers.Remove(
                "transfer-encoding");

            Response.Headers.Remove(
                "content-length");

            var responseBytes =
                Encoding.UTF8.GetBytes(upstreamBody);

            Response.ContentLength =
                responseBytes.Length;

            await Response.Body.WriteAsync(
                responseBytes,
                cancellationToken);

            await Response.Body.FlushAsync(
                cancellationToken);

            return new EmptyResult();
        }
        catch (NoHealthyNodeException ex)
        {
            _logger.LogWarning(
                ex,
                "No healthy inference node available");

            if (!Response.HasStarted)
            {
                return StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    new OpenAIErrorResponse
                    {
                        Error = new OpenAIError
                        {
                            Message =
                                "No healthy inference node available.",

                            Type =
                                "server_error",

                            Code =
                                "model_unavailable"
                        }
                    });
            }

            return new EmptyResult();
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation(
                "Client disconnected during OpenAI request");

            return new EmptyResult();
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "OpenAI proxy failed");

            if (!Response.HasStarted)
            {
                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new OpenAIErrorResponse
                    {
                        Error = new OpenAIError
                        {
                            Message =
                                "DataPdAI Gateway error",

                            Type =
                                "gateway_error",

                            Code =
                                "gateway_error"
                        }
                    });
            }

            return new EmptyResult();
        }
        finally
        {
            upstream?.Dispose();
        }
    }

    private static string AddWebSearchSources(
        string upstreamBody,
        WebSearchResponse webSearchResponse)
    {
        if (string.IsNullOrWhiteSpace(upstreamBody))
            return upstreamBody;

        JsonNode? root;

        try
        {
            root =
                JsonNode.Parse(upstreamBody);
        }
        catch
        {
            return upstreamBody;
        }

        if (root is not JsonObject rootObject)
            return upstreamBody;

        var sources =
            new JsonArray();

        var sourceNumber = 0;

        foreach (var result in webSearchResponse.Results)
        {
            if (string.IsNullOrWhiteSpace(result.Url))
                continue;

            sourceNumber++;

            var source =
                new JsonObject
                {
                    ["id"] = sourceNumber,
                    ["title"] =
                        result.Title ?? string.Empty,
                    ["url"] =
                        result.Url,
                    ["engine"] =
                        string.IsNullOrWhiteSpace(result.Engine)
                            ? null
                            : result.Engine
                };

            sources.Add(source);
        }

        if (sources.Count == 0)
            return upstreamBody;

        rootObject["web_search"] =
            new JsonObject
            {
                ["query"] =
                    webSearchResponse.Query,

                ["sources"] =
                    sources
            };

        return rootObject.ToJsonString(
            new JsonSerializerOptions
            {
                WriteIndented = false
            });
    }

    private void CopyHeaders(
        HttpResponseMessage response,
        bool removeContentLength = false)
    {
        foreach (var header in response.Headers)
        {
            if (IsHopByHop(header.Key))
                continue;

            if (removeContentLength &&
                header.Key.Equals(
                    "Content-Length",
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Response.Headers.TryAdd(
                header.Key,
                header.Value.ToArray());
        }

        foreach (var header in response.Content.Headers)
        {
            if (IsHopByHop(header.Key))
                continue;

            if (removeContentLength &&
                header.Key.Equals(
                    "Content-Length",
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Response.Headers.TryAdd(
                header.Key,
                header.Value.ToArray());
        }

        Response.Headers.Remove(
            "transfer-encoding");

        if (removeContentLength)
        {
            Response.Headers.Remove(
                "content-length");
        }
    }

    private static bool IsHopByHop(
        string header)
    {
        return
            header.Equals(
                "Connection",
                StringComparison.OrdinalIgnoreCase)

            || header.Equals(
                "Keep-Alive",
                StringComparison.OrdinalIgnoreCase)

            || header.Equals(
                "Proxy-Authenticate",
                StringComparison.OrdinalIgnoreCase)

            || header.Equals(
                "Proxy-Authorization",
                StringComparison.OrdinalIgnoreCase)

            || header.Equals(
                "TE",
                StringComparison.OrdinalIgnoreCase)

            || header.Equals(
                "Trailer",
                StringComparison.OrdinalIgnoreCase)

            || header.Equals(
                "Transfer-Encoding",
                StringComparison.OrdinalIgnoreCase)

            || header.Equals(
                "Upgrade",
                StringComparison.OrdinalIgnoreCase);
    }
}
