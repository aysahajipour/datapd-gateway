using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Authorize(Roles = SecurityOptions.AdminRole)]
[Route("api/admin/users")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminUsersController(GatewayDbContext db, JwtService jwt) : ControllerBase
{
    public static int CurrentMonth => DateTime.UtcNow.Year * 100 + DateTime.UtcNow.Month;

    [HttpGet]
    public async Task<IActionResult> List(string? search = null, bool? active = null,
        int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
    {
        if (page < 1 || page > 100000 || pageSize < 1 || pageSize > 100 || search?.Length > 100)
            return BadRequest(new { message = "Invalid search or pagination." });
        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(u => u.Name.ToLower().Contains(term) ||
                (u.Email != null && u.Email.ToLower().Contains(term)) ||
                (u.NormalizedPhone != null && u.NormalizedPhone.Contains(term)));
        }
        if (active.HasValue) query = query.Where(u => u.IsActive == active.Value);
        var total = await query.CountAsync(cancellationToken);
        var users = await query.OrderByDescending(u => u.CreatedAt).ThenBy(u => u.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return Ok(new { total, page, pageSize, month = CurrentMonth, items = users.Select(u => new {
            u.Id, u.Name, u.Email, phone = u.NormalizedPhone, u.IsActive, u.CreatedAt, u.LastLogin,
            u.MonthlyRequestLimit, monthlyRequests = u.UsageMonth == CurrentMonth ? u.MonthlyRequests : 0,
            u.TotalRequests, isAdmin = jwt.IsAdminEmail(u.Email)
        }) });
    }

    [HttpGet("summary")]
    public async Task<IActionResult> Summary(CancellationToken cancellationToken)
    {
        var month = CurrentMonth;
        return Ok(new {
            total = await db.Users.CountAsync(cancellationToken),
            active = await db.Users.CountAsync(u => u.IsActive, cancellationToken),
            monthlyRequests = await db.Users.Where(u => u.UsageMonth == month)
                .SumAsync(u => (long)u.MonthlyRequests, cancellationToken),
            month
        });
    }

    public sealed record UpdateUserRequest(
        [Required] bool? IsActive,
        [Range(0, 1000000)] int? MonthlyRequestLimit);

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor)) return Unauthorized();
        if (!User.IsInRole(SecurityOptions.AdminRole)) return Forbid();
        if (!request.IsActive.HasValue || request.MonthlyRequestLimit is < 0 or > 1000000)
            return BadRequest(new { message = "Invalid account settings." });
        var user = await db.Users.FindAsync(new object[] { id }, cancellationToken);
        if (user is null) return NotFound();
        if (!request.IsActive.Value && (id == actor || jwt.IsAdminEmail(user.Email)))
            return Conflict(new { message = "Administrative accounts cannot be disabled here." });
        db.AdminAudits.Add(new AdminAuditEntity {
            ActorId = actor, UserId = id, PreviousActive = user.IsActive, Active = request.IsActive.Value,
            PreviousLimit = user.MonthlyRequestLimit, Limit = request.MonthlyRequestLimit
        });
        user.IsActive = request.IsActive.Value;
        user.MonthlyRequestLimit = request.MonthlyRequestLimit;
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
