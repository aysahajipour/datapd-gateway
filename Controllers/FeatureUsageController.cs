using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using DataPdAI.Gateway.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
public sealed class FeatureUsageController(GatewayDbContext db, IConfiguration config) : ControllerBase
{
    public static readonly string[] Primary = ["chat", "calculator", "calendar_write"];
    public static readonly string[] Tools = ["math", "calendar", "calendar_action", "education", "web"];
    public sealed record FeatureEvent(string Feature, string Outcome, double DurationMs);
    public sealed record Batch(Guid RequestId, FeatureEvent[] Events);

    // Only the server BFF knows this credential. Browser-supplied identities are never accepted.
    [HttpPost("api/telemetry/features"), AllowAnonymous, RequestSizeLimit(8192)]
    public async Task<IActionResult> Record(Batch batch, CancellationToken ct)
    {
        var secret = config["FeatureTelemetry:Key"] ?? "";
        var supplied = Request.Headers["X-Feature-Telemetry-Key"].ToString();
        if (secret.Length < 32 || supplied.Length != secret.Length ||
            !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(supplied)))
            return Unauthorized();
        if (batch.RequestId == Guid.Empty || batch.Events is null || batch.Events.Length is < 1 or > 8 ||
            batch.Events.Select(e=>e?.Feature).Distinct().Count()!=batch.Events.Length ||
            batch.Events.Any(e=>e is null || (!Primary.Contains(e.Feature) && !Tools.Contains(e.Feature)) ||
                e.Outcome is not ("success" or "failed" or "cancelled") || !double.IsFinite(e.DurationMs) || e.DurationMs < 0 || e.DurationMs > 3600000))
            return BadRequest();
        Guid? userId = User.Identity?.IsAuthenticated == true && Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
        var now = DateTime.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var item in batch.Events)
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "FeatureUsageEvents" ("RequestId","Feature","Timestamp","UserId","Outcome","DurationMs")
                VALUES ({batch.RequestId},{item.Feature},{now},{userId},{item.Outcome},{item.DurationMs})
                ON CONFLICT ("RequestId","Feature") DO NOTHING
                """, ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    [HttpGet("api/admin/usage/features"), Authorize]
    public async Task<IActionResult> Report([FromQuery] int days = 7, CancellationToken ct = default)
    {
        if (days is not (1 or 7 or 30 or 90)) return BadRequest();
        var now = DateTime.UtcNow; var from = now.AddDays(-days);
        var query = db.FeatureUsageEvents.AsNoTracking().Where(e=>e.Timestamp >= from && e.Timestamp <= now);
        var summary = await query.GroupBy(e=>e.Feature).Select(g=>new {
            feature=g.Key, requests=g.Count(), succeeded=g.Count(e=>e.Outcome=="success"),
            failed=g.Count(e=>e.Outcome=="failed"), cancelled=g.Count(e=>e.Outcome=="cancelled"),
            users=g.Where(e=>e.UserId!=null).Select(e=>e.UserId).Distinct().Count(),
            guestRequests=g.Count(e=>e.UserId==null), averageMs=g.Average(e=>e.DurationMs)
        }).ToListAsync(ct);
        var uniqueUsers = await query.Where(e=>e.UserId!=null).Select(e=>e.UserId).Distinct().CountAsync(ct);
        var primaryTotal = summary.Where(e=>Primary.Contains(e.feature)).Sum(e=>e.requests);
        var chatTotal = summary.FirstOrDefault(e=>e.feature=="chat")?.requests ?? 0;
        // One user action can invoke several tools: these percentages deliberately do not sum to 100.
        var features = Primary.Concat(Tools).Select(feature=> {
            var row=summary.FirstOrDefault(e=>e.feature==feature); var primary=Primary.Contains(feature);
            return new {feature,kind=primary?"primary":"tool", requests=row?.requests??0, succeeded=row?.succeeded??0,
                failed=row?.failed??0,cancelled=row?.cancelled??0,users=row?.users??0,guestRequests=row?.guestRequests??0,
                averageMs=primary?row?.averageMs:null,
                requestPercent=(primary?primaryTotal:chatTotal)>0?Math.Round(100d*(row?.requests??0)/(primary?primaryTotal:chatTotal),1):0,
                userPercent=uniqueUsers>0?Math.Round(100d*(row?.users??0)/uniqueUsers,1):0};
        }).ToArray();
        var daily=await query.Where(e=>Primary.Contains(e.Feature)).GroupBy(e=>new {day=e.Timestamp.AddMinutes(210).Date,e.Feature})
            .Select(g=>new {day=g.Key.day,feature=g.Key.Feature,requests=g.Count(),failed=g.Count(e=>e.Outcome=="failed")}).OrderBy(e=>e.day).ToListAsync(ct);
        return Ok(new {from,to=now,days,timeZone="Asia/Tehran",primaryTotal,uniqueUsers,features,daily,
            trackingSince=config["FeatureTelemetry:StartedAt"],
            lastEvent=await db.FeatureUsageEvents.MaxAsync(e=>(DateTime?)e.Timestamp,ct),
            unavailable=new[]{new {feature="image",reason="تولید تصویر در نسخه فعلی فعال نیست."},new {feature="pdf",reason="مسیر تولید فایل PDF در نسخه فعلی فعال نیست."}}});
    }
}
