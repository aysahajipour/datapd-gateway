using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DataPdAI.Gateway.Controllers;

[Authorize(Roles = SecurityOptions.AdminRole)]
[ApiController]
[Route("api/[controller]")]
public class NodesController : ControllerBase
{
    private readonly INodeManager _nodeManager;

    public NodesController(INodeManager nodeManager)
    {
        _nodeManager = nodeManager;
    }

    /// <summary>
    /// دریافت لیست تمام Nodeها
    /// </summary>
    [HttpGet]
    public IActionResult GetAll()
    {
        return Ok(_nodeManager.GetAllNodes());
    }

    /// <summary>
    /// دریافت اطلاعات یک Node
    /// </summary>
    [HttpGet("{name}")]
    public IActionResult Get(string name)
    {
        var node = _nodeManager.GetNode(name);

        if (node == null)
        {
            return NotFound(new
            {
                Message = $"Node '{name}' not found."
            });
        }

        return Ok(node);
    }
}
