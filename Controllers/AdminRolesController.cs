using System.Text.Json;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace DataPdAI.Gateway.Controllers;
[ApiController,Authorize,Route("api/admin"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class AdminRolesController(GatewayDbContext db,AdminAccessService accessService,JwtService jwt):ControllerBase
{
    [HttpGet("access")]
    public async Task<IActionResult> Access(){var access=await accessService.Get(User);return access is null?Forbid():Ok(access);}
    [HttpGet("roles")]
    public async Task<IActionResult> List(){
        var roles=await db.AdminRoles.AsNoTracking().OrderBy(r=>r.Name).ToListAsync();
        var counts=await db.AdminMemberships.GroupBy(m=>m.RoleId).Select(g=>new{Id=g.Key,Count=g.Count()}).ToDictionaryAsync(g=>g.Id,g=>g.Count);
        return Ok(new{catalog=AdminAccessService.Catalog.Select(p=>new{key=p.Key,label=p.Value,superOnly=p.Key is "roles.manage" or "roles.assign" or "sales.manage" or "reports.view"}),items=roles.Select(r=>new{r.Id,r.Name,r.Kind,r.Revision,permissions=JsonSerializer.Deserialize<string[]>(r.PermissionsJson),members=counts.GetValueOrDefault(r.Id)})});
    }
    public sealed record RoleRequest(string Name,string Kind,string[] Permissions,int Revision);
    [HttpPost("roles")]
    public Task<IActionResult> Create(RoleRequest request)=>Save(null,request);
    [HttpPut("roles/{id:guid}")]
    public Task<IActionResult> Update(Guid id,RoleRequest request)=>Save(id,request);
    private async Task<IActionResult> Save(Guid? id,RoleRequest request){
        if(string.IsNullOrWhiteSpace(request.Name)||request.Name.Trim().Length>80||request.Kind is not("Admin" or "Other")||request.Permissions is null||request.Permissions.Length==0||request.Permissions.Length>AdminAccessService.Catalog.Count||request.Permissions.Any(p=>p is null||!AdminAccessService.Catalog.ContainsKey(p)||p is "roles.manage" or "roles.assign" or "sales.manage" or "reports.view"))return BadRequest(new{message="نام، نوع نقش یا دسترسی‌ها معتبر نیست."});
        if((request.Permissions.Any(p=>p is "users.status" or "users.quota" or "users.delete")&&!request.Permissions.Contains("users.view"))||(request.Permissions.Contains("keys.revoke")&&!request.Permissions.Contains("keys.view"))||(request.Permissions.Any(p=>p is "subscriptions.manage" or "plans.manage")&&!request.Permissions.Contains("subscriptions.view"))||(request.Permissions.Contains("monitoring.manage")&&!request.Permissions.Contains("monitoring.view")))return BadRequest(new{message="مجوز مشاهده بخش مربوطه نیز لازم است."});
        await using var tx=await db.Database.BeginTransactionAsync();await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(72345001)");
        var actor=await accessService.Get(User);if(actor?.Kind!="SuperAdmin")return Forbid();
        var role=id.HasValue?await db.AdminRoles.FindAsync(id.Value):new AdminRoleEntity();
        if(role is null)return NotFound();if(role.Kind=="SuperAdmin")return Conflict(new{message="دسترسی نقش سوپرادمین قابل ویرایش نیست."});
        if(id.HasValue&&role.Revision!=request.Revision)return Conflict(new{message="نقش تغییر کرده؛ صفحه را به‌روز کنید."});
        var name=request.Name.Trim();if(await db.AdminRoles.AnyAsync(r=>r.Id!=role.Id&&r.Name.ToLower()==name.ToLower()))return Conflict(new{message="نام نقش تکراری است."});
        var before=role.PermissionsJson;role.Name=name;role.Kind=request.Kind;role.PermissionsJson=JsonSerializer.Serialize(request.Permissions.Distinct().Order());if(id.HasValue)role.Revision++;else db.AdminRoles.Add(role);
        db.AdminSecurityAudits.Add(new(){ActorId=actor.UserId,Action=id.HasValue?"role.update":"role.create",Target=role.Id.ToString(),Details=JsonSerializer.Serialize(new{name,before,after=role.PermissionsJson})});
        await db.SaveChangesAsync();await tx.CommitAsync();return Ok(new{role.Id,role.Revision});
    }
    [HttpDelete("roles/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id){
        await using var tx=await db.Database.BeginTransactionAsync();await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(72345001)");
        var actor=await accessService.Get(User);if(actor?.Kind!="SuperAdmin")return Forbid();
        var role=await db.AdminRoles.FindAsync(id);if(role is null)return NotFound();
        if(role.Kind=="SuperAdmin"||await db.AdminMemberships.AnyAsync(m=>m.RoleId==id))return Conflict(new{message="نقش سوپرادمین یا نقش دارای عضو قابل حذف نیست."});
        db.AdminRoles.Remove(role);db.AdminSecurityAudits.Add(new(){ActorId=actor.UserId,Action="role.delete",Target=id.ToString(),Details=role.Name});await db.SaveChangesAsync();await tx.CommitAsync();return NoContent();
    }
    public sealed record AssignRequest(Guid? RoleId,Guid? ExpectedRoleId);
    [HttpPut("memberships/{userId:guid}")]
    public async Task<IActionResult> Assign(Guid userId,AssignRequest request){
        await using var tx=await db.Database.BeginTransactionAsync();await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(72345001)");
        var actor=await accessService.Get(User);if(actor?.Kind!="SuperAdmin")return Forbid();
        if(actor.UserId==userId)return Conflict(new{message="تغییر نقش خودتان مجاز نیست."});
        var user=await db.Users.FindAsync(userId);if(user is null||user.DeletedAt!=null)return NotFound();
        if(jwt.IsBootstrapAdminUser(user))return Conflict(new{message="دسترسی مدیر بازیابی از تنظیمات سرور مدیریت می‌شود."});
        var membership=await db.AdminMemberships.FindAsync(userId);
        if(membership?.RoleId!=request.ExpectedRoleId)return Conflict(new{message="نقش کاربر تغییر کرده؛ صفحه را به‌روز کنید."});
        var role=request.RoleId.HasValue?await db.AdminRoles.FindAsync(request.RoleId.Value):null;
        if(request.RoleId.HasValue&&role is null)return BadRequest();
        if(role is not null&&!user.IsActive)return Conflict(new{message="ابتدا حساب را فعال کنید."});
        if(membership is not null&&await db.AdminRoles.AnyAsync(r=>r.Id==membership.RoleId&&r.Kind=="SuperAdmin")&&role?.Kind!="SuperAdmin"){
            var count=await (from m in db.AdminMemberships join r in db.AdminRoles on m.RoleId equals r.Id join u in db.Users on m.UserId equals u.Id where r.Kind=="SuperAdmin"&&u.IsActive select m).CountAsync();
            if(count<=1)return Conflict(new{message="حداقل یک سوپرادمین فعال باید باقی بماند."});
        }
        var previous=membership?.RoleId;
        if(role is null){if(membership is not null)db.AdminMemberships.Remove(membership);}
        else if(membership is null)db.AdminMemberships.Add(new(){UserId=userId,RoleId=role.Id});else membership.RoleId=role.Id;
        user.IsAdmin=role is not null;
        db.AdminSecurityAudits.Add(new(){ActorId=actor.UserId,Action="role.assign",Target=userId.ToString(),Details=JsonSerializer.Serialize(new{previous,roleId=role?.Id})});
        await db.SaveChangesAsync();await tx.CommitAsync();return NoContent();
    }
    [HttpGet("security-audits")]
    public async Task<IActionResult> Audits(int page=1){if(page<1||page>100000)return BadRequest();return Ok(new{total=await db.AdminSecurityAudits.CountAsync(),items=await db.AdminSecurityAudits.AsNoTracking().OrderByDescending(a=>a.CreatedAt).Skip((page-1)*20).Take(20).ToListAsync()});}
}
