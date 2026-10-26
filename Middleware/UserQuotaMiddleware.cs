using System.Security.Claims;
using DataPdAI.Gateway.Controllers;
using DataPdAI.Gateway.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Middleware;

/// <summary>Atomic admission counter for signed-in chat. Anonymous/API-key clients keep existing policy.</summary>
public sealed class UserQuotaMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, GatewayDbContext db)
    {
        var header = context.Request.Headers.Authorization.ToString();
        var userToken = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) && header.Count(c => c == '.') == 2;
        if (context.Request.Path != "/v1/chat/completions" || !userToken)
        {
            await next(context);
            return;
        }
        if (context.User.Identity?.IsAuthenticated != true ||
            !Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
        {
            context.Response.StatusCode = 401;
            await context.Response.WriteAsJsonAsync(new { message = "Invalid or inactive session." });
            return;
        }
        var month = AdminUsersController.CurrentMonth;
        var now = DateTime.UtcNow;
        var subscriptions = db.UserSubscriptions.Where(s=>s.UserId==id&&!s.IsCancelled&&s.StartsAt<=now&&s.ExpiresAt>now);
        // One database UPDATE serializes concurrent requests, including across replicas.
        var changed = await db.Users.Where(u => u.Id == id && u.IsActive && u.DeletedAt==null &&
                ((subscriptions.Select(s=>(int?)s.MonthlyRequestLimit).FirstOrDefault() ?? u.MonthlyRequestLimit) == null ||
                (u.UsageMonth == month ? u.MonthlyRequests : 0) < (subscriptions.Select(s=>(int?)s.MonthlyRequestLimit).FirstOrDefault() ?? u.MonthlyRequestLimit)))
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.MonthlyRequests, u => u.UsageMonth == month ? u.MonthlyRequests + 1 : 1)
                .SetProperty(u => u.UsageMonth, month)
                .SetProperty(u => u.TotalRequests, u => u.TotalRequests + 1), context.RequestAborted);
        if (changed == 0)
        {
            context.Response.StatusCode = 429;
            await context.Response.WriteAsJsonAsync(new { message = "Monthly request limit reached.", code = "monthly_quota_exceeded" });
            return;
        }
        // Counts admitted attempts, even if inference subsequently fails or is cancelled.
        await next(context);
    }
}
