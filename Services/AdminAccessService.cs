using System.Security.Claims;
using System.Text.Json;
using DataPdAI.Gateway.Persistence;
using Microsoft.EntityFrameworkCore;
namespace DataPdAI.Gateway.Services;

public sealed record AdminAccess(Guid UserId, string Role, string Kind, string[] Permissions)
{
    public bool Allows(string permission) => Kind=="SuperAdmin" || Permissions.Contains(permission);
}
public sealed class AdminAccessService(GatewayDbContext db, JwtService jwt)
{
    public static readonly Dictionary<string,string> Catalog = new()
    {
        ["users.view"]="مشاهده کاربران",["users.status"]="فعال و غیرفعال‌کردن کاربران",["users.quota"]="تغییر سهمیه کاربران",
        ["users.delete"]="حذف کاربر",["subscriptions.view"]="مشاهده اشتراک و سفارش‌ها",["subscriptions.manage"]="تغییر اشتراک و تأیید پرداخت",["plans.manage"]="ویرایش پلن‌های اشتراک",
        ["sales.manage"]="تخصیص مشتری به کارشناس فروش (فقط سوپرادمین)",
        ["usage.view"]="مشاهده مصرف و گزارش‌ها",["services.view"]="مشاهده سلامت سرویس‌ها",
        ["monitoring.view"]="مشاهده مانیتورینگ سخت‌افزار و سرویس‌ها",
        ["monitoring.manage"]="ثبت مسئول و نتیجهٔ پیگیری هشدارها",
        ["reports.view"]="گزارش‌های مدیریتی و خروجی داده (فقط سوپرادمین)",
        ["keys.view"]="مشاهده فهرست کلیدها",["keys.create"]="ایجاد کلید API",["keys.revoke"]="ابطال کلید API",
        ["audits.view"]="مشاهده تاریخچه مدیریتی",["roles.view"]="مشاهده نقش‌ها",
        ["roles.manage"]="مدیریت نقش‌ها (فقط سوپرادمین)",["roles.assign"]="تخصیص نقش (فقط سوپرادمین)"
    };
    public static string[] DefaultPermissions => Catalog.Keys.Where(x=>x is not "roles.manage" and not "roles.assign" and not "sales.manage" and not "reports.view" and not "users.delete" and not "subscriptions.manage" and not "plans.manage" and not "monitoring.view" and not "monitoring.manage").ToArray();
    public async Task<AdminAccess?> Get(ClaimsPrincipal principal, CancellationToken ct=default)
    {
        if(!Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier),out var id))return null;
        var user=await db.Users.AsNoTracking().FirstOrDefaultAsync(u=>u.Id==id&&u.IsActive,ct);
        if(user is null)return null;
        var role=await (from membership in db.AdminMemberships join r in db.AdminRoles on membership.RoleId equals r.Id where membership.UserId==id select r).AsNoTracking().FirstOrDefaultAsync(ct);
        if(role is not null)return new(id,role.Name,role.Kind,role.Kind=="SuperAdmin"?Catalog.Keys.ToArray():JsonSerializer.Deserialize<string[]>(role.PermissionsJson)??[]);
        // Existing deployment bootstrap accounts remain recoverable; ordinary
        // legacy administrators receive operational permissions, never RBAC writes.
        if(jwt.IsBootstrapAdminUser(user))return new(id,"Super Admin","SuperAdmin",Catalog.Keys.ToArray());
        return user.IsAdmin?new(id,"Admin","Admin",DefaultPermissions):null;
    }
}
