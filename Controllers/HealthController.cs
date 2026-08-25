using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Route("health")]
public class HealthController : ControllerBase
{
    private readonly INodeManager _nodeManager;
    private readonly IHealthService _healthService;
    private readonly GatewayDbContext _db;

    public HealthController(
        INodeManager nodeManager,
        IHealthService healthService,
        GatewayDbContext db)
    {
        _nodeManager = nodeManager;
        _healthService = healthService;
        _db = db;
    }

    /// <summary>
    /// Aggregate service health: probes known GPU nodes.
    /// Returns 503 when no healthy inference node is available.
    /// </summary>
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

    /// <summary>
    /// Liveness: process is running. Does not depend on vLLM or SQL.
    /// </summary>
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

    /// <summary>
    /// Readiness: SQL reachable and at least one healthy GPU node is known.
    /// Suitable for orchestration / load balancer backends.
    /// </summary>
    [HttpGet("ready")]
    public async Task<IActionResult> Ready(CancellationToken cancellationToken)
    {
        var databaseOk = false;
        string? databaseError = null;

        try
        {
            databaseOk = await _db.Database.CanConnectAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            databaseError = ex.GetType().Name;
        }

        var healthyNodes = _nodeManager.GetHealthyNodes();
        var nodesReady = healthyNodes.Count > 0;
        var ready = databaseOk && nodesReady;

        var payload = new
        {
            status = ready ? "ready" : "not_ready",
            service = "DataPdAI.Gateway",
            timestamp = DateTime.UtcNow,
            checks = new
            {
                database = new
                {
                    ok = databaseOk,
                    error = databaseError
                },
                inference = new
                {
                    ok = nodesReady,
                    healthyNodeCount = healthyNodes.Count
                }
            }
        };

        if (ready)
            return Ok(payload);

        return StatusCode(StatusCodes.Status503ServiceUnavailable, payload);
    }
}
