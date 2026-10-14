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
    private readonly IWebSearchOrchestrator _webSearchOrchestrator;

    public OpenAIController(
        IGatewayService gatewayService,
        ILogger<OpenAIController> logger,
        IStreamProcessor streamProcessor,
        IWebSearchOrchestrator webSearchOrchestrator)
    {
        _gatewayService = gatewayService;
        _logger = logger;
        _streamProcessor = streamProcessor;
        _webSearchOrchestrator = webSearchOrchestrator;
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

            var webSearchEnabled =
                request.WebSearch is { } webSearchOption &&
                WebSearchRequestOption.IsEnabled(webSearchOption);

            if (webSearchEnabled)
            {
                /*
                 * Native tool-calling WebSearch path.
                 *
                 * The orchestrator performs the internal decision pass,
                 * executes WebSearch only when Qwen requests it, and then
                 * performs the final model call.
                 */
                upstream = await _webSearchOrchestrator.ExecuteAsync(
                    request,
                    HttpContext,
                    cancellationToken);
            }
            else
            {
                /*
                 * Normal request path.
                 *
                 * WebSearch is not enabled and the original request is
                 * forwarded exactly as before.
                 */
                request.WebSearch = null;

                var rebuiltBody =
                    System.Text.Json.JsonSerializer.Serialize(
                        request,
                        new System.Text.Json.JsonSerializerOptions
                        {
                            PropertyNamingPolicy =
                                System.Text.Json.JsonNamingPolicy.CamelCase,
                            DefaultIgnoreCondition =
                                System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
                        });

                var bodyBytes = Encoding.UTF8.GetBytes(rebuiltBody);

                Request.Body = new MemoryStream(bodyBytes);
                Request.ContentLength = bodyBytes.Length;
                Request.ContentType = "application/json";
                Request.Body.Position = 0;

                _logger.LogInformation(
                    "OpenAI request accepted Model={Model} Stream={Stream} BodyLength={Length} RequestId={RequestId}",
                    request.Model,
                    request.Stream,
                    bodyBytes.Length,
                    HttpContext.TraceIdentifier);

                upstream = await _gatewayService.ForwardAsync(
                    HttpContext,
                    cancellationToken);
            }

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
        catch (CircuitOpenException ex)
        {
            _logger.LogWarning(
                ex,
                "Circuit breaker is open");

            if (!Response.HasStarted)
            {
                return StatusCode(
                    ex.StatusCode,
                    new OpenAIErrorResponse
                    {
                        Error = new OpenAIError
                        {
                            Message = ex.Message,
                            Type = ex.ErrorType,
                            Code = ex.ErrorCode
                        }
                    });
            }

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
