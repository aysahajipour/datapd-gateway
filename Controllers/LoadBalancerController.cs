using DataPdAI.Gateway.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Route("api/load-balancer")]
public class LoadBalancerController : ControllerBase
{
    private readonly ILoadBalancer _loadBalancer;


    public LoadBalancerController(
        ILoadBalancer loadBalancer)
    {
        _loadBalancer = loadBalancer;
    }



    [HttpGet("nodes")]
    public IActionResult GetNodes()
    {
        var nodes = _loadBalancer
            .GetCandidateNodes();

        return Ok(nodes);
    }
}