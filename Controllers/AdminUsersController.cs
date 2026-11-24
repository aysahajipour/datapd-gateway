using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Services;
using DataPdAI.Gateway.Services.Sms;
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
    public async Task<IActionResult> List(string? search = null, bool? active = null, bool? admin = null, string? subscriptionStatus = null,
        int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
    {
        if (page < 1 || page > 100000 || pageSize < 1 || pageSize > 100 || search?.Length > 100 ||
            subscriptionStatus is not (null or "Active" or "Expired" or "Cancelled" or "none"))
            return BadRequest(new { message = "Invalid search or pagination." });
        var query = db.Users.AsNoTracking().Where(u=>u.DeletedAt==null);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            var phoneTerm = NormalizePhoneSearch(term);
            query = query.Where(u => u.Name.ToLower().Contains(term) ||
                (u.Email != null && u.Email.ToLower().Contains(term)) ||
                (u.NormalizedPhone != null && u.NormalizedPhone.Contains(phoneTerm)));
        }
        if (active.HasValue) query = query.Where(u => u.IsActive == active.Value);
        if (admin.HasValue) query = query.Where(u => u.IsAdmin == admin.Value);
        var now = DateTime.UtcNow;
        if (subscriptionStatus == "Active") query = query.Where(u => db.UserSubscriptions.Any(s => s.UserId == u.Id && !s.IsCancelled && s.StartsAt <= now && s.ExpiresAt > now));
        if (subscriptionStatus == "Expired") query = query.Where(u => db.UserSubscriptions.Any(s => s.UserId == u.Id && !s.IsCancelled && s.ExpiresAt <= now));
        if (subscriptionStatus == "Cancelled") query = query.Where(u => db.UserSubscriptions.Any(s => s.UserId == u.Id && s.IsCancelled));
        if (subscriptionStatus == "none") query = query.Where(u => !db.UserSubscriptions.Any(s => s.UserId == u.Id && !s.IsCancelled && s.StartsAt <= now && s.ExpiresAt > now));
        var total = await query.CountAsync(cancellationToken);
        var users = await query.OrderByDescending(u => u.CreatedAt).ThenBy(u => u.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var ids=users.Select(u=>u.Id).ToArray();
        var subscriptions=await db.UserSubscriptions.AsNoTracking().Where(s=>ids.Contains(s.UserId)).ToDictionaryAsync(s=>s.UserId,cancellationToken);
        var roles=await (from m in db.AdminMemberships join r in db.AdminRoles on m.RoleId equals r.Id where ids.Contains(m.UserId) select new{m.UserId,r.Id,r.Name,r.Kind}).ToDictionaryAsync(r=>r.UserId,cancellationToken);
        return Ok(new
        {
            total,
            page,
            pageSize,
            month = CurrentMonth,
            items = users.Select(u => new
            {
                u.Id,
                roleId=roles.GetValueOrDefault(u.Id)?.Id,
                roleName=roles.GetValueOrDefault(u.Id)?.Name ?? (jwt.IsBootstrapAdminUser(u)?"مدیر سیستمی":u.IsAdmin?"Admin":null),
                roleKind=roles.GetValueOrDefault(u.Id)?.Kind ?? (jwt.IsBootstrapAdminUser(u)?"SuperAdmin":u.IsAdmin?"Admin":null),
                isProtected=jwt.IsBootstrapAdminUser(u),
                u.Name,
                u.Email,
                phone = u.NormalizedPhone,
                u.IsActive,
                u.CreatedAt,
                u.LastLogin,
                u.MonthlyRequestLimit,
                subscription=subscriptions.GetValueOrDefault(u.Id) is {} sub ? new {
                    sub.PlanName, sub.ExpiresAt,
                    status=sub.IsCancelled?"Cancelled":sub.StartsAt>now?"Scheduled":sub.ExpiresAt<=now?"Expired":"Active"
                }:null,
                effectiveMonthlyRequestLimit=subscriptions.GetValueOrDefault(u.Id) is {} activeSub && !activeSub.IsCancelled && activeSub.StartsAt<=now && activeSub.ExpiresAt>now ? (int?)activeSub.MonthlyRequestLimit : u.MonthlyRequestLimit,
                monthlyRequests = u.UsageMonth == CurrentMonth ? u.MonthlyRequests : 0,
                u.TotalRequests,
                u.SalesOwnerId,
                isAdmin = jwt.IsAdminUser(u)
            })
        });
    }

    private static string NormalizePhoneSearch(string term)
    {
        // Keep name/email searches intact; only normalize phone-shaped input.
        if (!term.All(c => char.IsDigit(c) || char.IsWhiteSpace(c) || c is '+' or '-' or '(' or ')'))
            return term;
        var digits = new string(term.Where(char.IsDigit)
            .Select(c => (char)('0' + (int)char.GetNumericValue(c))).ToArray());
        if (digits.Length == 0) return term;
        if (digits.StartsWith("0098", StringComparison.Ordinal)) digits = digits[2..];
        return SmsIrMobileNormalizer.TryNormalize(digits, out var normalized) ? normalized : digits;
    }

    [HttpGet("summary")]
    public async Task<IActionResult> Summary(CancellationToken cancellationToken)
    {
        var month = CurrentMonth;
        var now = DateTime.UtcNow;
        return Ok(new
        {
            total = await db.Users.CountAsync(u=>u.DeletedAt==null,cancellationToken),
            active = await db.Users.CountAsync(u => u.IsActive && u.DeletedAt==null, cancellationToken),
            admins = await db.Users.CountAsync(u => u.IsAdmin && u.DeletedAt==null, cancellationToken),
            activeSubscriptions = await db.UserSubscriptions.CountAsync(s => !s.IsCancelled && s.StartsAt <= now && s.ExpiresAt > now && db.Users.Any(u => u.Id == s.UserId && u.DeletedAt == null), cancellationToken),
            cancelledSubscriptions = await db.UserSubscriptions.CountAsync(s => s.IsCancelled && db.Users.Any(u => u.Id == s.UserId && u.DeletedAt == null), cancellationToken),
            monthlyRequests = await db.Users.Where(u => u.DeletedAt == null && u.UsageMonth == month)
                .SumAsync(u => (long)u.MonthlyRequests, cancellationToken),
            month
        });
    }

    public sealed record UpdateUserRequest(
        [Required] bool? IsActive,
        [Range(0, 1000000)] int? MonthlyRequestLimit,
        [Required] bool? IsAdmin);

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor)) return Unauthorized();
        if (!User.IsInRole(SecurityOptions.AdminRole)) return Forbid();
        if (!request.IsActive.HasValue || !request.IsAdmin.HasValue || request.MonthlyRequestLimit is < 0 or > 1000000)
            return BadRequest(new { message = "Invalid account settings." });
        await using var tx=await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(72345001)",cancellationToken);
        var user = await db.Users.FindAsync(new object[] { id }, cancellationToken);
        if (user is null || user.DeletedAt!=null) return NotFound();
        if (!request.IsActive.Value && (id == actor || jwt.IsAdminUser(user)))
            return Conflict(new { message = "Administrative accounts cannot be disabled here." });
        if (!request.IsAdmin.Value && id == actor)
            return Conflict(new { message = "Administrators cannot revoke their own access." });
        if (!request.IsAdmin.Value && jwt.IsBootstrapAdminUser(user))
            return Conflict(new { message = "Bootstrap administrator access is managed by deployment configuration." });
        db.AdminAudits.Add(new AdminAuditEntity
        {
            ActorId = actor,
            UserId = id,
            PreviousActive = user.IsActive,
            Active = request.IsActive.Value,
            PreviousLimit = user.MonthlyRequestLimit,
            Limit = request.MonthlyRequestLimit,
            PreviousAdmin = jwt.IsAdminUser(user),
            Admin = request.IsAdmin.Value
        });
        db.AdminSecurityAudits.Add(new(){ActorId=actor,Action="user.update",Target=id.ToString(),Details=System.Text.Json.JsonSerializer.Serialize(new{before=new{user.IsActive,user.MonthlyRequestLimit},after=new{request.IsActive,request.MonthlyRequestLimit}})});
        user.IsActive = request.IsActive.Value;
        user.MonthlyRequestLimit = request.MonthlyRequestLimit;
        // Membership changes use the dedicated role endpoint. Preserve the stored
        // flag for bootstrap accounts whose effective admin role comes from config.
        if (!jwt.IsBootstrapAdminUser(user)) user.IsAdmin = request.IsAdmin.Value;
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        if(!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor))return Unauthorized();
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(72345001)",ct);
        var user=await db.Users.FindAsync(new object[]{id},ct);
        if(user is null||user.DeletedAt!=null)return NotFound();
        if(id==actor||jwt.IsAdminUser(user)||await db.AdminMemberships.AnyAsync(m=>m.UserId==id,ct))return Conflict(new{message="حساب خودتان، حساب سیستمی و مدیر قابل حذف نیست؛ ابتدا نقش مدیریتی کاربر را بردارید."});
        user.IsActive=false;user.DeletedAt=DateTime.UtcNow;
        await db.ApiKeys.Where(k=>k.UserId==id).ExecuteUpdateAsync(s=>s.SetProperty(k=>k.IsActive,false),ct);
        var subscription=await db.UserSubscriptions.FindAsync(new object[]{id},ct);if(subscription is not null){subscription.IsCancelled=true;subscription.Revision++;}
        await db.SubscriptionOrders.Where(o=>o.UserId==id&&o.Status=="Pending").ExecuteUpdateAsync(s=>s.SetProperty(o=>o.Status,"Rejected").SetProperty(o=>o.ReviewedBy,actor).SetProperty(o=>o.ReviewedAt,DateTime.UtcNow),ct);
        db.AdminSecurityAudits.Add(new(){ActorId=actor,Action="user.delete",Target=id.ToString(),Details="حذف منطقی: قطع دسترسی و نگهداری سوابق"});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return NoContent();
    }
}
