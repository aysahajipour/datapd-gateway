using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Route("health")]
public class HealthController : ControllerBase
{
    private readonly GatewayDbContext _db;
    private readonly INodeManager _nodeManager;

    public HealthController(
        GatewayDbContext db,
        INodeManager nodeManager)
    {
        _db = db;
        _nodeManager = nodeManager;
    }

    /// <summary>
    /// Legacy health endpoint (always OK).
    /// </summary>
    [HttpGet]
    public IActionResult Get()
    {
        return new JsonResult(new
        {
            status = "healthy",
            service = "DataPdAI.Gateway",
            timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// Liveness probe — process is up.
    /// </summary>
    [HttpGet("live")]
    public IActionResult Live()
    {
        return Ok(new
        {
            status = "ok",
            timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// Readiness probe — database reachable; optionally at least one healthy node.
    /// </summary>
    [HttpGet("ready")]
    public async Task<IActionResult> Ready(
        CancellationToken cancellationToken)
    {
        try
        {
            var canConnect =
                await _db.Database.CanConnectAsync(
                    cancellationToken);

            if (!canConnect)
            {
                return StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    new
                    {
                        status = "not_ready",
                        database = "unreachable",
                        timestamp = DateTime.UtcNow
                    });
            }

            var healthyNodes =
                _nodeManager.GetHealthyNodes();

            var hasHealthyNode =
                healthyNodes.Count > 0;

            if (!hasHealthyNode)
            {
                return StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    new
                    {
                        status = "not_ready",
                        database = "ok",
                        nodes = "none_healthy",
                        timestamp = DateTime.UtcNow
                    });
            }

            return Ok(new
            {
                status = "ready",
                database = "ok",
                healthyNodes = healthyNodes.Count,
                timestamp = DateTime.UtcNow
            });
        }
        catch (Exception)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new
                {
                    status = "not_ready",
                    database = "error",
                    timestamp = DateTime.UtcNow
                });
        }
    }
}
