using DataPdAI.Gateway.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace DataPdAI.Gateway.Controllers;


[Authorize]
[ApiController]
[Route("api/admin")]
public class AdminController : ControllerBase
{
    private readonly IAdminService _adminService;
    private readonly INodeMonitoringService _nodes;
    private readonly IUsageAnalyticsService _analytics;



    public AdminController(
    IUsageAnalyticsService analytics,
    INodeMonitoringService nodes,
    IAdminService adminService)
    {
        _analytics = analytics;
        _nodes = nodes;
        _adminService = adminService;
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
}