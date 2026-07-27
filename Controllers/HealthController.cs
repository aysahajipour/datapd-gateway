using Microsoft.AspNetCore.Mvc;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Route("health")]
public class HealthController : ControllerBase
{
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
}