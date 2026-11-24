using DataPdAI.Gateway.Services;
using DataPdAI.Gateway.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
namespace DataPdAI.Gateway.Middleware;
public sealed class AdminPermissionsMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context,AdminAccessService accessService,GatewayDbContext db,JwtService jwt)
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
            _ when path.StartsWith("/api/admin/alerts/")=>method=="GET"?"monitoring.view":"monitoring.manage",
            _ when path.StartsWith("/api/admin/reports/")=>"reports.view",
            _ when path.StartsWith("/api/admin/sales/")=>method=="GET"?"subscriptions.view":"sales.manage",
            _ when path.StartsWith("/api/admin/billing/plans")=>method=="GET"?"subscriptions.view":"plans.manage",
            _ when path.StartsWith("/api/admin/billing/")=>method=="GET"?"subscriptions.view":"subscriptions.manage",
            _ when path.StartsWith("/api/admin/users")=>method=="DELETE"?"users.delete":"users.view",
            _ when path.StartsWith("/api/admin/usage/")=>"usage.view",
            "/api/admin/metrics"=>"usage.view",
            _ when path.StartsWith("/api/admin/nodes")=>"services.view",
            "/api/admin/service-health"=>"services.view",
            "/api/admin/audits"=>"audits.view",
            _ when path.StartsWith("/api/admin/api-keys")=>method=="GET"?"keys.view":method=="POST"?"keys.create":method=="DELETE"?"keys.revoke":null,
            _=>null
        };
        if(permission is null || (permission!="access"&&!access.Allows(permission)) || (permission is "roles.manage" or "roles.assign" or "sales.manage" or "reports.view" && access.Kind!="SuperAdmin")){context.Response.StatusCode=403;return;}
        if(path=="/api/admin/sales/report"&&!access.Allows("users.view")){context.Response.StatusCode=403;return;}
        if(method=="PUT"&&path.StartsWith("/api/admin/users/"))
        {
            context.Request.EnableBuffering();
            try {
                using var data=await JsonDocument.ParseAsync(context.Request.Body,cancellationToken:context.RequestAborted);
                if(!Guid.TryParse(path.Split('/').Last(),out var id)){context.Response.StatusCode=400;return;}
                var user=await db.Users.AsNoTracking().FirstOrDefaultAsync(u=>u.Id==id,context.RequestAborted);
                if(user is not null){
                    var input=data.RootElement.Deserialize<DataPdAI.Gateway.Controllers.AdminUsersController.UpdateUserRequest>(new JsonSerializerOptions{PropertyNameCaseInsensitive=true});
                    if(input is null){context.Response.StatusCode=400;return;}
                    bool denied=(input.IsActive.HasValue&&input.IsActive.Value!=user.IsActive&&!access.Allows("users.status")) ||
                        (input.MonthlyRequestLimit!=user.MonthlyRequestLimit&&!access.Allows("users.quota")) ||
                        (input.IsAdmin.HasValue&&input.IsAdmin.Value!=jwt.IsAdminUser(user));
                    if(denied){context.Response.StatusCode=403;return;}
                }
            }catch(JsonException){context.Response.StatusCode=400;return;}
            catch(InvalidOperationException){context.Response.StatusCode=400;return;}
            finally{context.Request.Body.Position=0;}
        }
        if(path.StartsWith("/api/admin/api-keys") && method is "POST" or "DELETE"){
            await using var tx=await db.Database.BeginTransactionAsync(context.RequestAborted);
            var original=context.Response.Body;await using var buffer=new MemoryStream();context.Response.Body=buffer;
            try{
                await next(context);
                if(context.Response.StatusCode is >=200 and <300){
                    db.AdminSecurityAudits.Add(new(){ActorId=access.UserId,Action=method=="POST"?"key.create":"key.revoke",Target=method=="POST"?access.UserId.ToString():path.Split('/').Last(),Details=""});
                    await db.SaveChangesAsync(context.RequestAborted);await tx.CommitAsync(context.RequestAborted);
                }
                buffer.Position=0;await buffer.CopyToAsync(original,context.RequestAborted);
            }finally{context.Response.Body=original;}
        }else await next(context);
    }
}
