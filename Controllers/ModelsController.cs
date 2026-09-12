using DataPdAI.Gateway.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Route("v1/models")]
public sealed class ModelsController : ControllerBase
{
    private readonly IModelRegistry _modelRegistry;

    public ModelsController(
        IModelRegistry modelRegistry)
    {
        _modelRegistry = modelRegistry;
    }

    [HttpGet]
    public async Task<IActionResult> Get(
        CancellationToken cancellationToken)
    {
        var models =
            await _modelRegistry.GetModelsAsync(
                cancellationToken);

        return Ok(new
        {
            @object = "list",
            data = models
        });
    }
}
