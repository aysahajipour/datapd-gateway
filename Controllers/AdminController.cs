using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Contracts.Admin;
using DataPdAI.Gateway.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DataPdAI.Gateway.Controllers;


[Authorize(Roles = SecurityOptions.AdminRole)]
[ApiController]
[Route("api/admin")]
public class AdminController : ControllerBase
{
    private readonly IAdminService _adminService;
    private readonly INodeMonitoringService _nodes;
    private readonly IUsageAnalyticsService _analytics;
    private readonly IApiKeyService _apiKeys;

    public AdminController(
        IUsageAnalyticsService analytics,
        INodeMonitoringService nodes,
        IAdminService adminService,
        IApiKeyService apiKeys)
    {
        _analytics = analytics;
        _nodes = nodes;
        _adminService = adminService;
        _apiKeys = apiKeys;
    }

    [HttpGet("usage/summary")]
    public async Task<IActionResult> Summary(
        CancellationToken cancellationToken)
    {
        var result =
            await _analytics.GetSummaryAsync(
                cancellationToken);

        return Ok(result);
    }

    [HttpGet("usage/recent")]
    public async Task<IActionResult> Recent(
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        var result =
            await _analytics.GetRecentAsync(
                limit,
                cancellationToken);

        return Ok(result);
    }

    [HttpGet("usage/models")]
    public async Task<IActionResult> UsageByModels(
        CancellationToken cancellationToken)
    {
        var result =
            await _analytics.GetByModelAsync(
                cancellationToken);

        return Ok(result);
    }

    [HttpGet("usage/nodes")]
    public async Task<IActionResult> UsageByNodes(
        CancellationToken cancellationToken)
    {
        var result =
            await _analytics.GetByNodeAsync(
                cancellationToken);

        return Ok(result);
    }

    [HttpGet("usage/daily")]
    public async Task<IActionResult> DailyUsage(
        CancellationToken cancellationToken)
    {
        var result =
            await _analytics.GetDailyUsageAsync(
                cancellationToken);

        return Ok(result);
    }

    [HttpPost("api-keys")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateApiKey(
        [FromBody] CreateApiKeyRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var created = await _apiKeys.CreateAsync(request, cancellationToken);
            return CreatedAtAction(
                nameof(GetApiKey),
                new { id = created.Id },
                created);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("api-keys/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetApiKey(
        Guid id,
        CancellationToken cancellationToken)
    {
        var key = await _apiKeys.GetAsync(id, cancellationToken);
        if (key is null)
            return NotFound(new { error = "API key not found." });

        return Ok(key);
    }

    [HttpGet("api-keys")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ListApiKeys(
        [FromQuery] Guid userId,
        CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty)
            return BadRequest(new { error = "userId is required." });

        var keys = await _apiKeys.ListByUserAsync(userId, cancellationToken);
        return Ok(keys);
    }

    [HttpPut("api-keys/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateApiKey(
        Guid id,
        [FromBody] UpdateApiKeyRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var updated = await _apiKeys.UpdateAsync(id, request, cancellationToken);
            if (updated is null)
                return NotFound(new { error = "API key not found." });

            return Ok(updated);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpDelete("api-keys/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RevokeApiKey(
        Guid id,
        CancellationToken cancellationToken)
    {
        var revoked = await _apiKeys.RevokeAsync(id, cancellationToken);
        if (!revoked)
            return NotFound(new { error = "API key not found." });

        return NoContent();
    }

    [HttpGet("nodes")]
    public IActionResult GetNodes()
    {
        return Ok(
            _nodes.GetAll());
    }

    [HttpGet("nodes/healthy")]
    public IActionResult GetHealthyNodes()
    {
        return Ok(
            _nodes.GetHealthy());
    }

    [HttpGet("nodes/{name}")]
    public IActionResult GetNode(
        string name)
    {
        var node =
            _nodes.Get(name);

        if (node == null)
            return NotFound(
                new
                {
                    message = "Node not found"
                });

        return Ok(node);
    }

    [HttpGet("metrics")]
    public IActionResult Metrics()
    {
        var result =
            _adminService.GetMetrics();

        return Ok(result);
    }
}
