using System.Security.Claims;
using System.Text.Json;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Authorize(Roles = SecurityOptions.AdminRole)]
[Route("api/admin/sales")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminSalesController(GatewayDbContext db) : ControllerBase
{
    [HttpGet("report")]
    public async Task<IActionResult> Report(CancellationToken cancellationToken)
    {
        var eligible = await (from membership in db.AdminMemberships.AsNoTracking()
            join role in db.AdminRoles on membership.RoleId equals role.Id
            where role.Name.ToLower().Contains("sales") || role.Name.Contains("فروش")
            select membership.UserId).ToListAsync(cancellationToken);
        var assigned = await db.Users.AsNoTracking().Where(u => u.SalesOwnerId.HasValue)
            .Select(u => u.SalesOwnerId!.Value).Distinct().ToListAsync(cancellationToken);
        var historical = await db.SubscriptionOrders.AsNoTracking().Where(o => o.SalesOwnerId.HasValue)
            .Select(o => o.SalesOwnerId!.Value).Distinct().ToListAsync(cancellationToken);
        var ids = eligible.Concat(assigned).Concat(historical).Distinct().ToArray();
        var owners = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.Name, u.Email, u.NormalizedPhone, u.IsActive, u.DeletedAt })
            .ToListAsync(cancellationToken);
        var customers = await db.Users.AsNoTracking().Where(u => u.DeletedAt == null && u.SalesOwnerId.HasValue)
            .GroupBy(u => u.SalesOwnerId!.Value)
            .Select(g => new { OwnerId = g.Key, Count = g.Count() }).ToListAsync(cancellationToken);
        var orders = await db.SubscriptionOrders.AsNoTracking().Where(o => o.SalesOwnerId.HasValue)
            .GroupBy(o => o.SalesOwnerId!.Value)
            .Select(g => new { OwnerId = g.Key, Pending = g.Count(o => o.Status == "Pending"),
                Approved = g.Count(o => o.Status == "Approved"), Rejected = g.Count(o => o.Status == "Rejected"),
                ApprovedRevenueToman = g.Sum(o => o.Status == "Approved" ? o.PriceToman : 0L) })
            .ToListAsync(cancellationToken);
        return Ok(new { people = owners.Select(owner => new
        {
            owner.Id, owner.Name, owner.Email, phone = owner.NormalizedPhone,
            isActive = owner.IsActive && owner.DeletedAt == null,
            eligible = eligible.Contains(owner.Id) && owner.IsActive && owner.DeletedAt == null,
            assignedCustomers = customers.FirstOrDefault(x => x.OwnerId == owner.Id)?.Count ?? 0,
            pendingOrders = orders.FirstOrDefault(x => x.OwnerId == owner.Id)?.Pending ?? 0,
            approvedOrders = orders.FirstOrDefault(x => x.OwnerId == owner.Id)?.Approved ?? 0,
            rejectedOrders = orders.FirstOrDefault(x => x.OwnerId == owner.Id)?.Rejected ?? 0,
            approvedRevenueToman = orders.FirstOrDefault(x => x.OwnerId == owner.Id)?.ApprovedRevenueToman ?? 0L,
        }) });
    }

    public sealed record AssignmentRequest(Guid? OwnerId, Guid? ExpectedOwnerId);

    [HttpPut("assign/{customerId:guid}")]
    public async Task<IActionResult> Assign(Guid customerId, AssignmentRequest request, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor)) return Unauthorized();
        if (request.OwnerId == customerId) return BadRequest(new { message = "کاربر نمی‌تواند کارشناس فروش خودش باشد." });
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(72345001)", cancellationToken);
        var customer = await db.Users.FindAsync(new object[] { customerId }, cancellationToken);
        if (customer is null || customer.DeletedAt != null) return NotFound();
        if (customer.SalesOwnerId != request.ExpectedOwnerId) return Conflict(new { message = "کارشناس این مشتری تغییر کرده است؛ دوباره بارگذاری کنید." });
        if (request.OwnerId.HasValue)
        {
            var allowed = await (from membership in db.AdminMemberships
                join role in db.AdminRoles on membership.RoleId equals role.Id
                join user in db.Users on membership.UserId equals user.Id
                where membership.UserId == request.OwnerId.Value && user.IsActive && user.DeletedAt == null &&
                    (role.Name.ToLower().Contains("sales") || role.Name.Contains("فروش"))
                select user.Id).AnyAsync(cancellationToken);
            if (!allowed) return BadRequest(new { message = "کارشناس فروش فعال انتخاب کنید." });
        }
        var previous = customer.SalesOwnerId;
        customer.SalesOwnerId = request.OwnerId;
        db.AdminSecurityAudits.Add(new() { ActorId = actor, Action = "sales.assign", Target = customerId.ToString(),
            Details = JsonSerializer.Serialize(new { previous, current = request.OwnerId }) });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }
}
