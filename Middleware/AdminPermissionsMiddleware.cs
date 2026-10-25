using DataPdAI.Gateway.Services;
using DataPdAI.Gateway.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
namespace DataPdAI.Gateway.Middleware;
public sealed class AdminPermissionsMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context,AdminAccessService accessService,GatewayDbContext db)
    {
        var path=context.Request.Path.Value?.TrimEnd('/').ToLowerInvariant()??"";
        if(!path.StartsWith("/api/admin/")){await next(context);return;}
        var access=await accessService.Get(context.User,context.RequestAborted);
        if(access is null){context.Response.StatusCode=context.User.Identity?.IsAuthenticated==true?403:401;return;}
        context.Items["AdminAccess"]=access;
        var method=context.Request.Method;
        string? permission=path switch {
            "/api/admin/access"=>"access",
            "/api/admin/roles"=>method=="GET"?"roles.view":"roles.manage",
            _ when path.StartsWith("/api/admin/roles/")=>"roles.manage",
            _ when path.StartsWith("/api/admin/memberships/")=>"roles.assign",
            "/api/admin/security-audits"=>"audits.view",
            _ when path.StartsWith("/api/admin/users")=>"users.view",
            _ when path.StartsWith("/api/admin/usage/")=>"usage.view",
            "/api/admin/metrics"=>"usage.view",
            _ when path.StartsWith("/api/admin/nodes")=>"services.view",
            "/api/admin/service-health"=>"services.view",
            "/api/admin/audits"=>"audits.view",
            _ when path.StartsWith("/api/admin/api-keys")=>method=="GET"?"keys.view":method=="POST"?"keys.create":method=="DELETE"?"keys.revoke":null,
            _=>null
        };
        if(permission is null || (permission!="access"&&!access.Allows(permission)) || (permission is "roles.manage" or "roles.assign" && access.Kind!="SuperAdmin")){context.Response.StatusCode=403;return;}
        if(method=="PUT"&&path.StartsWith("/api/admin/users/"))
        {
            context.Request.EnableBuffering();
            try {
                using var data=await JsonDocument.ParseAsync(context.Request.Body,cancellationToken:context.RequestAborted);
                if(!Guid.TryParse(path.Split('/').Last(),out var id)){context.Response.StatusCode=400;return;}
                var user=await db.Users.AsNoTracking().FirstOrDefaultAsync(u=>u.Id==id,context.RequestAborted);
                if(user is not null){
                    var root=data.RootElement;
                    bool denied=(root.TryGetProperty("isActive",out var active)&&active.GetBoolean()!=user.IsActive&&!access.Allows("users.status")) ||
                        (root.TryGetProperty("monthlyRequestLimit",out var limit)&&(limit.ValueKind==JsonValueKind.Null?(int?)null:limit.GetInt32())!=user.MonthlyRequestLimit&&!access.Allows("users.quota")) ||
                        (root.TryGetProperty("isAdmin",out var admin)&&admin.GetBoolean()!=user.IsAdmin);
                    if(denied){context.Response.StatusCode=403;return;}
                }
            }catch(JsonException){context.Response.StatusCode=400;return;}
            catch(InvalidOperationException){context.Response.StatusCode=400;return;}
            finally{context.Request.Body.Position=0;}
        }
        await next(context);
    }
}
