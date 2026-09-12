using DataPdAI.Gateway.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Route("v1")]
public class EmbeddingsController : ControllerBase
{
    private readonly IGatewayService _gatewayService;

    private readonly ILogger<EmbeddingsController> _logger;

    public EmbeddingsController(
        IGatewayService gatewayService,
        ILogger<EmbeddingsController> logger)
    {
        _gatewayService = gatewayService;
        _logger = logger;
    }

    [HttpPost("embeddings")]
    public async Task Embeddings(
        CancellationToken cancellationToken)
    {
        HttpResponseMessage? upstream = null;

        try
        {
            upstream =
                await _gatewayService.ForwardAsync(
                    HttpContext,
                    cancellationToken);

            Response.StatusCode =
                (int)upstream.StatusCode;

            foreach (var header in upstream.Headers)
            {
                Response.Headers.TryAdd(
                    header.Key,
                    header.Value.ToArray());
            }

            foreach (var header in upstream.Content.Headers)
            {
                Response.Headers.TryAdd(
                    header.Key,
                    header.Value.ToArray());
            }

            Response.Headers.Remove("transfer-encoding");

            if (upstream.Content.Headers.ContentType != null)
            {
                Response.ContentType =
                    upstream.Content.Headers.ContentType.ToString();
            }

            await using var stream =
                await upstream.Content.ReadAsStreamAsync(
                    cancellationToken);

            await stream.CopyToAsync(
                Response.Body,
                cancellationToken);

            await Response.Body.FlushAsync(
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation(
                "Embedding request cancelled.");
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Embedding request failed.");

            if (!Response.HasStarted)
            {
                Response.StatusCode = 500;

                await Response.WriteAsJsonAsync(
                    new
                    {
                        error = new
                        {
                            message = "Gateway internal error",
                            type = "gateway_error"
                        }
                    });
            }
        }
        finally
        {
            upstream?.Dispose();
        }
    }
}
