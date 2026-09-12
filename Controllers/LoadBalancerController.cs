using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DataPdAI.Gateway.Controllers;

[Authorize(Roles = SecurityOptions.AdminRole)]
[ApiController]
[Route("api/load-balancer")]
public class LoadBalancerController : ControllerBase
{
    private readonly ILoadBalancer _loadBalancer;
    private readonly INodeManager _nodeManager;


    public LoadBalancerController(
        ILoadBalancer loadBalancer,
        INodeManager nodeManager)
    {
        _loadBalancer = loadBalancer;
        _nodeManager = nodeManager;
    }



    [HttpGet("nodes")]
    public IActionResult GetNodes()
    {
        var nodes =
            _nodeManager.GetHealthyNodes();

        return Ok(nodes);
    }



    [HttpGet("select")]
    public IActionResult SelectNode()
    {
        var nodes =
            _nodeManager.GetHealthyNodes();


        var selected =
            _loadBalancer.SelectNode(nodes);


        if (selected == null)
        {
            return NotFound(new
            {
                message = "No available GPU node"
            });
        }


        return Ok(selected);
    }
}
