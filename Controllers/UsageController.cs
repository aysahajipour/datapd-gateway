using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DataPdAI.Gateway.Controllers;


[Authorize(Roles = SecurityOptions.AdminRole)]
[ApiController]
[Route("admin/usage")]
public sealed class UsageController : ControllerBase
{

    private readonly IUsageStore _usageStore;


    public UsageController(
        IUsageStore usageStore)
    {
        _usageStore = usageStore;
    }



    [HttpGet]
    public async Task<IActionResult> GetAll(
        CancellationToken cancellationToken)
    {

        var records =
            await _usageStore.GetAllAsync(
                cancellationToken);


        return Ok(records);

    }




    [HttpDelete]
    public async Task<IActionResult> Clear(
        CancellationToken cancellationToken)
    {

        await _usageStore.ClearAsync(
            cancellationToken);


        return Ok(new
        {
            message =
                "Usage cleared successfully"
        });

    }

}
