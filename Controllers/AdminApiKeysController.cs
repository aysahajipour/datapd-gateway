using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Authorize(Roles = SecurityOptions.AdminRole)]
[Route("api/admin/api-keys")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminApiKeysController(GatewayDbContext db, IApiKeyService apiKeys) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var items = await db.ApiKeys.AsNoTracking()
            .OrderByDescending(k => k.CreatedAt)
            .Select(k => new
            {
                k.Id,
                k.Name,
                k.UserId,
                owner = k.User.Name,
                k.CreatedAt,
                k.LastUsedAt,
                k.IsActive
            }).ToListAsync(cancellationToken);
        return Ok(new { items });
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken cancellationToken)
    {
        if (!await db.ApiKeys.AnyAsync(k => k.Id == id, cancellationToken))
            return NotFound();
        await apiKeys.RevokeAsync(id, cancellationToken);
        return NoContent();
    }
}
