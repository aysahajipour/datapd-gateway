using DataPdAI.Gateway.Exceptions;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using Microsoft.AspNetCore.Mvc;
using System.Text;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Route("v1")]
public class OpenAIController : ControllerBase
{
    private readonly IGatewayService _gatewayService;
    private readonly ILogger<OpenAIController> _logger;
    private readonly IStreamProcessor _streamProcessor;

    public OpenAIController(
        IGatewayService gatewayService,
        ILogger<OpenAIController> logger,
        IStreamProcessor streamProcessor)
    {
        _gatewayService = gatewayService;
        _logger = logger;
        _streamProcessor = streamProcessor;
    }

    [HttpPost("chat/completions")]
    [Produces("application/json", "text/event-stream")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(OpenAIErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(OpenAIErrorResponse), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(OpenAIErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(OpenAIErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ChatCompletions(
        [FromBody] OpenAIChatRequest request,
        CancellationToken cancellationToken)
    {
        HttpContext.Items["Model"] = request.Model;
        HttpContext.Items["IsStreaming"] = request.Stream;

        HttpResponseMessage? upstream = null;

        WebSearchAugmentation? webSearch = null;

        try
        {
            _logger.LogInformation(
                "MODEL FROM CONTROLLER => {Model}",
                request.Model);

            if (request.WebSearch is { } webSearchOption)
            {
                request.WebSearch = null;

                if (WebSearchRequestOption.IsEnabled(webSearchOption))
                {
                    var allowFallback = WebSearchRequestOption.AllowsFallback(webSearchOption);

                    var augmenter = HttpContext.RequestServices
                        .GetRequiredService<IWebSearchAugmenter>();

                    try
                    {
                        webSearch = await augmenter.AugmentAsync(
                            request,
                            cancellationToken);

                        _logger.LogInformation(
                            "WebSearch applied Status={Status} Results={Results} ContextChars={ContextChars} RequestId={RequestId}",
                            webSearch.Status,
                            webSearch.ResultCount,
                            webSearch.ContextChars,
                            HttpContext.TraceIdentifier);
                    }
                    catch (WebSearchException ex) when (allowFallback && !ex.IsRequestError)
                    {
                        webSearch = augmenter.ApplyUnavailable(request, ex.Code);

                        _logger.LogWarning(
                            "WebSearch unavailable, answering without web results Code={Code} RequestId={RequestId}",
                            ex.Code,
                            HttpContext.TraceIdentifier);
                    }
                }
            }

            /*
             * IMPORTANT:
             *
             * ASP.NET Core model binding has already consumed
             * Request.Body at this point.
             *
             * Enable buffering before model binding would be ideal,
             * but since the body is already consumed, rebuild the
             * request body from the successfully deserialized model.
             *
             * This guarantees GatewayService/RequestBuilder receives
             * a non-empty JSON body.
             */

            var rebuiltBody = System.Text.Json.JsonSerializer.Serialize(
                request,
                new System.Text.Json.JsonSerializerOptions
                {
                    PropertyNamingPolicy =
                        System.Text.Json.JsonNamingPolicy.CamelCase,
                    DefaultIgnoreCondition =
                        System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
                });

            /*
             * Replace the consumed request body with a fresh stream.
             */

            var bodyBytes = Encoding.UTF8.GetBytes(rebuiltBody);

            Request.Body = new MemoryStream(bodyBytes);

            Request.ContentLength = bodyBytes.Length;

            Request.ContentType = "application/json";

            /*
             * Make sure RequestBuilder starts from the beginning.
             */

            Request.Body.Position = 0;

            _logger.LogInformation(
                "OpenAI request accepted Model={Model} Stream={Stream} BodyLength={Length} RequestId={RequestId}",
                request.Model,
                request.Stream,
                bodyBytes.Length,
                HttpContext.TraceIdentifier);

            /*
             * Forward to GatewayService.
             */

            upstream = await _gatewayService.ForwardAsync(
                HttpContext,
                cancellationToken);

            Response.StatusCode =
                (int)upstream.StatusCode;

            CopyHeaders(upstream);

            if (webSearch is not null)
            {
                Response.Headers["X-Web-Search"] = webSearch.Status;
                Response.Headers["X-Web-Search-Results"] =
                    webSearch.ResultCount.ToString(System.Globalization.CultureInfo.InvariantCulture);

                if (webSearch.FailureCode is not null)
                    Response.Headers["X-Web-Search-Error"] = webSearch.FailureCode;
            }

            var contentType =
                upstream.Content.Headers.ContentType?.ToString();

            if (!string.IsNullOrWhiteSpace(contentType))
            {
                Response.ContentType = contentType;
            }

            /*
             * SSE / streaming response.
             */

            if (
                contentType != null &&
                contentType.Contains(
                    "text/event-stream",
                    StringComparison.OrdinalIgnoreCase)
            )
            {
                Response.Headers.Append(
                    "Cache-Control",
                    "no-cache");

                Response.Headers.Append(
                    "X-Accel-Buffering",
                    "no");
            }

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
        catch (WebSearchException ex)
        {
            _logger.LogWarning(
                "WebSearch request failed Code={Code} Status={Status} RequestId={RequestId}",
                ex.Code,
                ex.StatusCode,
                HttpContext.TraceIdentifier);

            return StatusCode(
                ex.StatusCode,
                new OpenAIErrorResponse
                {
                    Error = new OpenAIError
                    {
                        Message = ex.Message,
                        Type = ex.ErrorType,
                        Code = ex.Code
                    }
                });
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

    private void CopyHeaders(
        HttpResponseMessage response)
    {
        foreach (var header in response.Headers)
        {
            if (IsHopByHop(header.Key))
                continue;

            Response.Headers.TryAdd(
                header.Key,
                header.Value.ToArray());
        }

        foreach (var header in response.Content.Headers)
        {
            if (IsHopByHop(header.Key))
                continue;

            Response.Headers.TryAdd(
                header.Key,
                header.Value.ToArray());
        }

        Response.Headers.Remove(
            "transfer-encoding");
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
