using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Authorize(Roles = SecurityOptions.AdminRole)]
[Route("api/admin/alerts")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminAlertsController(GatewayDbContext db) : ControllerBase
{
    public sealed record AlertUpdateRequest(string Status, string? Note, Guid? OwnerId);

    [HttpGet("state")]
    public async Task<IActionResult> State([FromQuery] string? ids, CancellationToken cancellationToken)
    {
        var requested = (ids ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Distinct().ToArray();
        if (requested.Length > 20 || requested.Any(id => !Regex.IsMatch(id, "^[a-f0-9]{64}$")))
            return BadRequest(new { message = "شناسهٔ هشدار معتبر نیست." });
        var events = requested.Length == 0 ? new List<AdminSecurityAuditEntity>() : await db.AdminSecurityAudits.AsNoTracking()
            .Where(a => a.Action == "alert.update" && requested.Contains(a.Target))
            .OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id)
            .ToListAsync(cancellationToken);
        var latest = events.GroupBy(a => a.Target).ToDictionary(group => group.Key, group => group.First());
        var members = await db.Users.AsNoTracking().Where(u => u.DeletedAt == null && u.IsActive &&
            (u.IsAdmin || db.AdminMemberships.Any(m => m.UserId == u.Id)))
            .OrderBy(u => u.Name).Select(u => new { u.Id, u.Name, u.Email }).Take(500)
            .ToListAsync(cancellationToken);
        var states = latest.ToDictionary(pair => pair.Key, pair =>
        {
            var update = JsonSerializer.Deserialize<AlertUpdateRequest>(pair.Value.Details);
            return new { status = update?.Status ?? "new", note = update?.Note ?? "",
                ownerId = update?.OwnerId, ownerName = members.FirstOrDefault(m => m.Id == update?.OwnerId)?.Name,
                actorId = pair.Value.ActorId, updatedAt = pair.Value.CreatedAt };
        });
        return Ok(new { states, assignees = members });
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(string id, AlertUpdateRequest request, CancellationToken cancellationToken)
    {
        if (!Regex.IsMatch(id, "^[a-f0-9]{64}$")) return BadRequest(new { message = "شناسهٔ هشدار معتبر نیست." });
        if (request.Status is not ("investigating" or "resolved") || request.Note?.Length > 500 ||
            (request.Status == "resolved" && string.IsNullOrWhiteSpace(request.Note)))
            return BadRequest(new { message = "وضعیت یا توضیح پیگیری معتبر نیست." });
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor)) return Unauthorized();
        var owner = request.OwnerId ?? actor;
        if (!await db.Users.AnyAsync(u => u.Id == owner && u.DeletedAt == null && u.IsActive &&
            (u.IsAdmin || db.AdminMemberships.Any(m => m.UserId == u.Id)), cancellationToken))
            return BadRequest(new { message = "مسئول پیگیری باید مدیر فعال باشد." });
        db.AdminSecurityAudits.Add(new() { ActorId = actor, Action = "alert.update", Target = id,
            Details = JsonSerializer.Serialize(new AlertUpdateRequest(request.Status, request.Note?.Trim(), owner)) });
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
