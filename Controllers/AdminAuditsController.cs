using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Authorize(Roles = SecurityOptions.AdminRole)]
[Route("api/admin/audits")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminAuditsController(GatewayDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(int page = 1, int pageSize = 30,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest(new { message = "Invalid pagination." });

        var query = db.AdminAudits.AsNoTracking().OrderByDescending(a => a.CreatedAt);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(a => new
            {
                a.Id,
                a.CreatedAt,
                a.ActorId,
                a.UserId,
                actor = db.Users.Where(u => u.Id == a.ActorId).Select(u => u.Name ?? u.Email ?? u.NormalizedPhone).FirstOrDefault(),
                user = db.Users.Where(u => u.Id == a.UserId).Select(u => u.Name ?? u.Email ?? u.NormalizedPhone).FirstOrDefault(),
                a.PreviousActive,
                a.Active,
                a.PreviousLimit,
                a.Limit,
                a.PreviousAdmin,
                a.Admin
            }).ToListAsync(cancellationToken);

        return Ok(new { total, page, pageSize, items = rows });
    }
}
