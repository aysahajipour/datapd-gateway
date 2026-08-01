using DataPdAI.Gateway.Contracts.Admin;
using DataPdAI.Gateway.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Route("admin")]
public sealed class AdminController : ControllerBase
{
    private readonly IApiKeyService _apiKeyService;

    public AdminController(
        IApiKeyService apiKeyService)
    {
        _apiKeyService = apiKeyService;
    }

    [HttpPost("apikeys")]
    public async Task<IActionResult> CreateApiKey(
        [FromBody] CreateApiKeyRequest request,
        CancellationToken cancellationToken)
    {
        if (request.UserId == Guid.Empty)
        {
            return BadRequest("UserId is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest("Name is required.");
        }

        var apiKey =
            await _apiKeyService.CreateAsync(
                request.UserId,
                request.Name,
                cancellationToken);

        return Ok(new
        {
            apiKey
        });
    }
}