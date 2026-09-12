using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using Microsoft.AspNetCore.Mvc;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Route("v1/web")]
public sealed class WebSearchController : ControllerBase
{
    private readonly IWebSearchService _webSearchService;
    private readonly ILogger<WebSearchController> _logger;

    public WebSearchController(
        IWebSearchService webSearchService,
        ILogger<WebSearchController> logger)
    {
        _webSearchService = webSearchService;
        _logger = logger;
    }

    [HttpPost("search")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(WebSearchResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Search(
        [FromBody] WebSearchRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Query))
        {
            return BadRequest(new
            {
                error = "Search query cannot be empty."
            });
        }

        try
        {
            var result = await _webSearchService.SearchAsync(
                request,
                cancellationToken);

            return Ok(result);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation(
                "Web search request was cancelled.");

            return new EmptyResult();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(
                ex,
                "Web search service is unavailable.");

            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new
                {
                    error = "Web search service is unavailable."
                });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Web search request failed.");

            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new
                {
                    error = "Web search failed."
                });
        }
    }
}
