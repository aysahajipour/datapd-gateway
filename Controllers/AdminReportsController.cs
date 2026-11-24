using System.Globalization;
using System.Text;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Authorize(Roles = SecurityOptions.AdminRole)]
[Route("api/admin/reports")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminReportsController(GatewayDbContext db) : ControllerBase
{
    private static bool ValidDays(int days) => days is 7 or 30 or 90 or 365;
    private static string Cell(object? value)
    {
        var text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        if (text.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@') text = "'" + text;
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
    private static string Row(params object?[] fields) => string.Join(',', fields.Select(Cell)) + "\r\n";
    private FileContentResult Csv(string name, StringBuilder content) => File(
        new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(content.ToString())).ToArray(),
        "text/csv; charset=utf-8", name);

    [HttpGet("summary")]
    public async Task<IActionResult> Summary([FromQuery] int days = 30, CancellationToken cancellationToken = default)
    {
        if (!ValidDays(days)) return BadRequest(new { message = "بازهٔ گزارش معتبر نیست." });
        var to = DateTime.UtcNow; var from = to.AddDays(-days);
        return Ok(new
        {
            from, to, days,
            registrations = await db.Users.CountAsync(u => u.DeletedAt == null && u.CreatedAt >= from && u.CreatedAt <= to, cancellationToken),
            createdOrders = await db.SubscriptionOrders.CountAsync(o => o.CreatedAt >= from && o.CreatedAt <= to, cancellationToken),
            approvedOrders = await db.SubscriptionOrders.CountAsync(o => o.Status == "Approved" && o.ReviewedAt >= from && o.ReviewedAt <= to, cancellationToken),
            approvedRevenueToman = await db.SubscriptionOrders.Where(o => o.Status == "Approved" && o.ReviewedAt >= from && o.ReviewedAt <= to)
                .SumAsync(o => (long?)o.PriceToman, cancellationToken) ?? 0,
            primaryRequests = await db.FeatureUsageEvents.CountAsync(e => e.Timestamp >= from && e.Timestamp <= to &&
                (e.Feature == "chat" || e.Feature == "calculator" || e.Feature == "calendar_write"), cancellationToken),
            activeSubscriptions = await db.UserSubscriptions.CountAsync(s => !s.IsCancelled && s.StartsAt <= to && s.ExpiresAt > to &&
                db.Users.Any(u => u.Id == s.UserId && u.DeletedAt == null), cancellationToken),
        });
    }

    [HttpGet("users.csv")]
    public async Task<IActionResult> UsersCsv([FromQuery] int days = 30, CancellationToken cancellationToken = default)
    {
        if (!ValidDays(days)) return BadRequest();
        var from = DateTime.UtcNow.AddDays(-days);
        var rows = await db.Users.AsNoTracking().Where(u => u.DeletedAt == null && u.CreatedAt >= from)
            .OrderBy(u => u.CreatedAt).Select(u => new { u.Id, u.Name, u.Email, u.NormalizedPhone, u.CreatedAt, u.IsActive, u.SalesOwnerId })
            .ToListAsync(cancellationToken);
        var content = new StringBuilder(Row("user_id", "name", "email", "phone", "created_at_utc", "active", "sales_owner_id"));
        foreach (var user in rows) content.Append(Row(user.Id, user.Name, user.Email, user.NormalizedPhone, user.CreatedAt.ToString("O"), user.IsActive, user.SalesOwnerId));
        return Csv($"vitmeet-users-{days}d.csv", content);
    }

    [HttpGet("orders.csv")]
    public async Task<IActionResult> OrdersCsv([FromQuery] int days = 30, CancellationToken cancellationToken = default)
    {
        if (!ValidDays(days)) return BadRequest();
        var from = DateTime.UtcNow.AddDays(-days);
        var rows = await db.SubscriptionOrders.AsNoTracking().Where(o => o.CreatedAt >= from)
            .OrderBy(o => o.CreatedAt).Select(o => new { o.Id, o.UserId, o.SalesOwnerId, o.PlanName, o.PriceToman,
                o.Status, o.CreatedAt, o.ReviewedAt }).ToListAsync(cancellationToken);
        var content = new StringBuilder(Row("order_id", "user_id", "sales_owner_id", "plan", "price_toman", "status", "created_at_utc", "reviewed_at_utc"));
        foreach (var order in rows) content.Append(Row(order.Id, order.UserId, order.SalesOwnerId, order.PlanName, order.PriceToman,
            order.Status, order.CreatedAt.ToString("O"), order.ReviewedAt?.ToString("O")));
        return Csv($"vitmeet-orders-{days}d.csv", content);
    }

    [HttpGet("subscriptions.csv")]
    public async Task<IActionResult> SubscriptionsCsv(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var rows = await (from sub in db.UserSubscriptions.AsNoTracking()
            join user in db.Users on sub.UserId equals user.Id
            where user.DeletedAt == null
            orderby sub.ExpiresAt
            select new { sub.UserId, sub.PlanName, sub.StartsAt, sub.ExpiresAt, sub.MonthlyRequestLimit, sub.IsCancelled })
            .ToListAsync(cancellationToken);
        var content = new StringBuilder(Row("user_id", "plan", "status", "starts_at_utc", "expires_at_utc", "monthly_request_limit"));
        foreach (var sub in rows) content.Append(Row(sub.UserId, sub.PlanName,
            sub.IsCancelled ? "Cancelled" : sub.StartsAt > now ? "Scheduled" : sub.ExpiresAt <= now ? "Expired" : "Active",
            sub.StartsAt.ToString("O"), sub.ExpiresAt.ToString("O"), sub.MonthlyRequestLimit));
        return Csv("vitmeet-subscriptions-current.csv", content);
    }

    [HttpGet("usage.csv")]
    public async Task<IActionResult> UsageCsv([FromQuery] int days = 30, CancellationToken cancellationToken = default)
    {
        if (!ValidDays(days)) return BadRequest();
        var from = DateTime.UtcNow.AddDays(-days);
        var rows = await db.FeatureUsageEvents.AsNoTracking().Where(e => e.Timestamp >= from)
            .GroupBy(e => new { e.Feature, e.Outcome })
            .Select(group => new { group.Key.Feature, group.Key.Outcome, Requests = group.Count() })
            .OrderBy(row => row.Feature).ThenBy(row => row.Outcome).ToListAsync(cancellationToken);
        var content = new StringBuilder(Row("feature", "outcome", "requests"));
        foreach (var row in rows) content.Append(Row(row.Feature, row.Outcome, row.Requests));
        return Csv($"vitmeet-usage-{days}d.csv", content);
    }
}
