using System.Security.Claims;
using System.Text.Json;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Controllers;

[ApiController,Authorize,Route("api/billing"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class BillingController(GatewayDbContext db):ControllerBase
{
    [HttpGet("plans"),AllowAnonymous]
    public async Task<IActionResult> Plans()=>Ok(new{checkoutMode="ManualReview",items=await db.SubscriptionPlans.AsNoTracking().Where(p=>p.IsActive).OrderBy(p=>p.PriceToman).ToListAsync()});
    [HttpGet("me")]
    public async Task<IActionResult> Me(){
        if(!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id))return Unauthorized();
        var subscription=await db.UserSubscriptions.AsNoTracking().SingleOrDefaultAsync(s=>s.UserId==id);
        var user=await db.Users.AsNoTracking().SingleAsync(u=>u.Id==id);
        return Ok(new{subscription,active=Active(subscription),baseMonthlyRequestLimit=user.MonthlyRequestLimit,monthlyRequestLimit=Active(subscription)?subscription!.MonthlyRequestLimit:user.MonthlyRequestLimit,monthlyRequests=user.UsageMonth==AdminUsersController.CurrentMonth?user.MonthlyRequests:0,orders=await db.SubscriptionOrders.AsNoTracking().Where(o=>o.UserId==id).OrderByDescending(o=>o.CreatedAt).Take(30).ToListAsync()});
    }
    public static bool Active(UserSubscriptionEntity? s)=>s is not null&&!s.IsCancelled&&s.StartsAt<=DateTime.UtcNow&&s.ExpiresAt>DateTime.UtcNow;
    public sealed record OrderRequest(string PlanId,Guid RequestId,int PlanRevision);
    [HttpPost("orders")]
    public async Task<IActionResult> Order(OrderRequest request){
        if(!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id))return Unauthorized();
        if(request.RequestId==Guid.Empty)return BadRequest();
        await using var tx=await db.Database.BeginTransactionAsync();await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(72345001)");
        var previous=await db.SubscriptionOrders.SingleOrDefaultAsync(o=>o.UserId==id&&o.RequestId==request.RequestId);if(previous is not null)return Ok(previous);
        var user=await db.Users.SingleOrDefaultAsync(u=>u.Id==id&&u.IsActive&&u.DeletedAt==null);if(user is null)return Unauthorized();
        var plan=await db.SubscriptionPlans.SingleOrDefaultAsync(p=>p.Id==request.PlanId&&p.IsActive);if(plan is null)return BadRequest(new{message="این پلن در دسترس نیست."});
        if(plan.Revision!=request.PlanRevision)return Conflict(new{message="مشخصات پلن تغییر کرده است؛ صفحه را تازه کنید."});
        if(await db.SubscriptionOrders.AnyAsync(o=>o.UserId==id&&o.Status=="Pending"))return Conflict(new{message="یک درخواست خرید در انتظار بررسی دارید."});
        var order=new SubscriptionOrderEntity{UserId=id,SalesOwnerId=user.SalesOwnerId,RequestId=request.RequestId,PlanId=plan.Id,PlanName=plan.Name,PriceToman=plan.PriceToman,DurationDays=plan.DurationDays,MonthlyRequestLimit=plan.MonthlyRequestLimit};
        db.SubscriptionOrders.Add(order);await db.SaveChangesAsync();await tx.CommitAsync();return Ok(order);
    }
}

[ApiController,Authorize,Route("api/admin/billing"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class AdminBillingController(GatewayDbContext db):ControllerBase
{
    private Guid Actor=>Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private void Audit(string action,string target,object details)=>db.AdminSecurityAudits.Add(new(){ActorId=Actor,Action=action,Target=target,Details=JsonSerializer.Serialize(details)});
    [HttpGet("summary")]
    public async Task<IActionResult> Summary(CancellationToken cancellationToken) => Ok(new
    {
        pendingOrders = await db.SubscriptionOrders.CountAsync(o => o.Status == "Pending", cancellationToken)
    });
    [HttpGet("plans")]
    public async Task<IActionResult> Plans()=>Ok(new{items=await db.SubscriptionPlans.AsNoTracking().OrderBy(p=>p.PriceToman).ToListAsync()});
    public sealed record PlanRequest(string Name,long PriceToman,int DurationDays,int MonthlyRequestLimit,bool IsActive,int Revision);
    [HttpPut("plans/{id}")]
    public async Task<IActionResult> Plan(string id,PlanRequest request){
        if(string.IsNullOrWhiteSpace(request.Name)||request.Name.Length>80||request.PriceToman<0||request.PriceToman>1000000000||request.DurationDays is <1 or >366||request.MonthlyRequestLimit is <1 or >1000000)return BadRequest(new{message="نام، قیمت، مدت یا سهمیه پلن معتبر نیست."});
        await using var tx=await db.Database.BeginTransactionAsync();await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(72345001)");
        var plan=await db.SubscriptionPlans.FindAsync(id);if(plan is null)return NotFound();if(plan.Revision!=request.Revision)return Conflict(new{message="پلن تغییر کرده است؛ دوباره بارگذاری کنید."});
        var before=JsonSerializer.Serialize(plan);plan.Name=request.Name.Trim();plan.PriceToman=request.PriceToman;plan.DurationDays=request.DurationDays;plan.MonthlyRequestLimit=request.MonthlyRequestLimit;plan.IsActive=request.IsActive;plan.Revision++;
        Audit("plan.update",id,new{before,after=plan});await db.SaveChangesAsync();await tx.CommitAsync();return Ok(plan);
    }
    [HttpGet("orders")]
    public async Task<IActionResult> Orders(int page=1){
        if(page<1||page>100000)return BadRequest();
        return Ok(new{total=await db.SubscriptionOrders.CountAsync(),items=await (from o in db.SubscriptionOrders.AsNoTracking() join u in db.Users on o.UserId equals u.Id orderby o.CreatedAt descending select new{order=o,userName=u.Name}).Skip((page-1)*20).Take(20).ToListAsync()});
    }
    [HttpGet("subscriptions/{userId:guid}")]
    public async Task<IActionResult> Subscription(Guid userId){var subscription=await db.UserSubscriptions.AsNoTracking().SingleOrDefaultAsync(s=>s.UserId==userId);return Ok(new{subscription,active=BillingController.Active(subscription)});}
    public sealed record SubscriptionRequest(string PlanId,DateTimeOffset ExpiresAt,int ExpectedRevision,string Reason,bool Cancel=false);
    [HttpPut("subscriptions/{userId:guid}")]
    public async Task<IActionResult> Subscription(Guid userId,SubscriptionRequest request){
        if(string.IsNullOrWhiteSpace(request.Reason)||request.Reason.Length>500||(!request.Cancel&&(request.ExpiresAt<=DateTimeOffset.UtcNow||request.ExpiresAt>DateTimeOffset.UtcNow.AddYears(5))))return BadRequest(new{message="دلیل تغییر و تاریخ پایان معتبر لازم است."});
        await using var tx=await db.Database.BeginTransactionAsync();await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(72345001)");
        if(!await db.Users.AnyAsync(u=>u.Id==userId&&u.DeletedAt==null&&u.IsActive))return Conflict(new{message="حساب فعال نیست."});
        var sub=await db.UserSubscriptions.FindAsync(userId);if((sub?.Revision??0)!=request.ExpectedRevision)return Conflict(new{message="اشتراک تغییر کرده؛ دوباره بارگذاری کنید."});
        var before=sub is null?null:JsonSerializer.Serialize(sub);
        if(request.Cancel){if(sub is null)return NotFound();sub.IsCancelled=true;sub.Revision++;}
        else{
            var plan=await db.SubscriptionPlans.SingleOrDefaultAsync(p=>p.Id==request.PlanId&&p.IsActive);if(plan is null)return BadRequest(new{message="پلن فعال انتخاب کنید."});
            if(sub is null){sub=new(){UserId=userId};db.UserSubscriptions.Add(sub);}else sub.Revision++;
            sub.PlanId=plan.Id;sub.PlanName=plan.Name;sub.StartsAt=DateTime.UtcNow;sub.ExpiresAt=request.ExpiresAt.UtcDateTime;sub.MonthlyRequestLimit=plan.MonthlyRequestLimit;sub.IsCancelled=false;
        }
        Audit("subscription.update",userId.ToString(),new{before,after=sub,reason=request.Reason.Trim()});await db.SaveChangesAsync();await tx.CommitAsync();return Ok(sub);
    }
    public sealed record ReviewRequest(bool Approve,string Reason,string? PaymentReference);
    [HttpPut("orders/{id:guid}")]
    public async Task<IActionResult> Review(Guid id,ReviewRequest request){
        if(string.IsNullOrWhiteSpace(request.Reason)||request.Reason.Length>500||(request.Approve&&(string.IsNullOrWhiteSpace(request.PaymentReference)||request.PaymentReference.Length>120)))return BadRequest(new{message="دلیل بررسی و برای تأیید، شماره پیگیری پرداخت لازم است."});
        await using var tx=await db.Database.BeginTransactionAsync();await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(72345001)");
        var order=await db.SubscriptionOrders.FindAsync(id);if(order is null)return NotFound();if(order.Status!="Pending")return Conflict(new{message="این سفارش قبلاً بررسی شده است."});
        if(request.Approve){
            if(!await db.Users.AnyAsync(u=>u.Id==order.UserId&&u.IsActive&&u.DeletedAt==null))return Conflict(new{message="حساب فعال نیست."});
            var reference=request.PaymentReference!.Trim();if(await db.SubscriptionOrders.AnyAsync(o=>o.PaymentReference==reference))return Conflict(new{message="این شماره پیگیری قبلاً ثبت شده است."});
            order.PaymentReference=reference;
            var sub=await db.UserSubscriptions.FindAsync(order.UserId);var extend=BillingController.Active(sub)&&sub!.PlanId==order.PlanId;
            if(sub is null){sub=new(){UserId=order.UserId};db.UserSubscriptions.Add(sub);}else sub.Revision++;
            sub.ExpiresAt=(extend?sub.ExpiresAt:DateTime.UtcNow).AddDays(order.DurationDays);if(!extend)sub.StartsAt=DateTime.UtcNow;
            sub.PlanId=order.PlanId;sub.PlanName=order.PlanName;sub.MonthlyRequestLimit=order.MonthlyRequestLimit;sub.IsCancelled=false;
        }
        order.Status=request.Approve?"Approved":"Rejected";order.ReviewedAt=DateTime.UtcNow;order.ReviewedBy=Actor;
        Audit(request.Approve?"order.approve":"order.reject",id.ToString(),new{order.UserId,order.PlanId,order.PriceToman,order.PaymentReference,reason=request.Reason.Trim()});await db.SaveChangesAsync();await tx.CommitAsync();return Ok(order);
    }
}
