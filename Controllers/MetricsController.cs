using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DataPdAI.Gateway.Controllers;


[Authorize(Roles = SecurityOptions.AdminRole)]
[ApiController]
[Route("admin/metrics")]
public sealed class MetricsController : ControllerBase
{

    private readonly IMetricsService _metricsService;


    public MetricsController(
        IMetricsService metricsService)
    {
        _metricsService = metricsService;
    }



    [HttpGet]
    public IActionResult Get()
    {

        var metrics =
            _metricsService.GetMetrics();


        return Ok(metrics);

    }



    [HttpDelete]
    public IActionResult Reset()
    {

        _metricsService.Reset();


        return Ok(new
        {
            message =
            "Metrics reset successfully"
        });

    }

}
