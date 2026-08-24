using DataPdAI.Gateway.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Route("health")]
public class HealthController : ControllerBase
{
    private readonly INodeManager _nodeManager;
    private readonly IHealthService _healthService;

    public HealthController(
        INodeManager nodeManager,
        IHealthService healthService)
    {
        _nodeManager = nodeManager;
        _healthService = healthService;
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var nodes = _nodeManager.GetAllNodes();

        foreach (var node in nodes)
        {
            await _healthService.CheckNodeAsync(node, cancellationToken);
        }

        var healthy = _nodeManager.GetHealthyNodes();
        var isHealthy = healthy.Count > 0;

        var payload = new
        {
            status = isHealthy ? "healthy" : "unhealthy",
            service = "DataPdAI.Gateway",
            timestamp = DateTime.UtcNow,
            nodes = nodes.Select(n => new
            {
                n.Name,
                n.IsHealthy,
                n.CurrentModel
            })
        };

        if (isHealthy)
            return Ok(payload);

        return StatusCode(StatusCodes.Status503ServiceUnavailable, payload);
    }

    [HttpGet("live")]
    public IActionResult Live()
    {
        return Ok(new
        {
            status = "live",
            service = "DataPdAI.Gateway",
            timestamp = DateTime.UtcNow
        });
    }
}
