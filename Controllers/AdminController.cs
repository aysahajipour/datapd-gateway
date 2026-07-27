using DataPdAI.Gateway.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Route("admin")]
public sealed class AdminController : ControllerBase
{
    private readonly IAdminService _adminService;

    public AdminController(IAdminService adminService)
    {
        _adminService = adminService;
    }

    [HttpGet("nodes")]
    public IActionResult GetNodes()
    {
        return Ok(_adminService.GetNodes());
    }
}