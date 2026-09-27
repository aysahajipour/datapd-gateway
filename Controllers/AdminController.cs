using System.Security.Claims;
using DataPdAI.Gateway.Configuration;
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
    private readonly IApiKeyService _apiKeyService;

    public AdminController(
        IUsageAnalyticsService analytics,
        INodeMonitoringService nodes,
        IAdminService adminService,
        IApiKeyService apiKeyService)
    {
        _analytics = analytics;
        _nodes = nodes;
        _adminService = adminService;
        _apiKeyService = apiKeyService;
    }





    // ==================================================
    // Usage Analytics
    // ==================================================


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






    // ==================================================
    // Node Monitoring
    // ==================================================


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

    /// <summary>
    /// Creates a new API key for service-to-service access (e.g. Chatbot → Gateway).
    /// The raw key is returned once and never stored.
    /// </summary>
    [HttpPost("api-keys")]
    public async Task<IActionResult> CreateApiKey(
        [FromBody] CreateApiKeyRequest request,
        CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true)
            return Unauthorized();

        // Explicit guard for unit-testability (framework authorization still applies).
        var role = User.FindFirstValue(ClaimTypes.Role);
        if (!string.Equals(role, SecurityOptions.AdminRole, StringComparison.Ordinal))
            return Forbid();

        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdValue, out var userId))
            return Unauthorized();

        var name = string.IsNullOrWhiteSpace(request?.Name)
            ? "default"
            : request.Name.Trim();

        var rawKey = await _apiKeyService.CreateAsync(
            userId,
            name,
            cancellationToken);

        return Ok(new
        {
            name,
            apiKey = rawKey,
            message = "Store this API key securely. It will not be shown again."
        });
    }
}

public sealed class CreateApiKeyRequest
{
    public string? Name { get; set; }
}