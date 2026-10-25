using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;
namespace DataPdAI.Gateway.Tests;
public sealed class AdminRbacTests:IAsyncLifetime
{
    private readonly PostgreSqlContainer postgres=new PostgreSqlBuilder().WithImage("postgres:16-alpine").Build();
    private GatewayDbContext Db()=>new(new DbContextOptionsBuilder<GatewayDbContext>().UseNpgsql(postgres.GetConnectionString()).Options);
    public async Task InitializeAsync(){await postgres.StartAsync();await using var db=Db();await db.Database.MigrateAsync();}
    public Task DisposeAsync()=>postgres.DisposeAsync().AsTask();
    private sealed class Factory(Dictionary<string,string?> config):WebApplicationFactory<Program>{protected override IHost CreateHost(IHostBuilder b){b.ConfigureHostConfiguration(c=>c.AddInMemoryCollection(config));return base.CreateHost(b);}}
    [Fact]
    public async Task Permissions_roles_concurrency_and_privilege_escalation_are_enforced_over_http()
    {
        var root=new UserEntity{Id=Guid.NewGuid(),Name="root",IsAdmin=true};var limited=new UserEntity{Id=Guid.NewGuid(),Name="limited",IsAdmin=true};var target=new UserEntity{Id=Guid.NewGuid(),Name="target"};
        var role=new AdminRoleEntity{Name="Support",PermissionsJson="[\"users.view\",\"users.quota\"]"};
        await using(var db=Db()){db.Users.AddRange(root,limited,target);db.AdminRoles.Add(role);db.AdminMemberships.AddRange(new(){UserId=root.Id,RoleId=Guid.Parse("11111111-1111-4111-8111-111111111111")},new(){UserId=limited.Id,RoleId=role.Id});await db.SaveChangesAsync();}
        var config=new Dictionary<string,string?>{["Jwt:Key"]="rbac-tests-only-key-12345678901234567890123456789",["ConnectionStrings:GatewayDatabase"]=postgres.GetConnectionString(),["RateLimit:Enabled"]="false",["ApiKey:Enabled"]="false",["Otp:Enabled"]="false",["Sms:Enabled"]="false"};
        config["Jwt:Issuer"]="DataPdAI.Gateway";config["Jwt:Audience"]="DataPdAI.Gateway";
        await using var factory=new Factory(config).WithWebHostBuilder(b=>{b.UseEnvironment("Development");b.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(config));});
        using var client=factory.CreateClient();var jwt=new JwtService(new ConfigurationBuilder().AddInMemoryCollection(config).Build());
        var token=jwt.GenerateToken(limited);client.DefaultRequestHeaders.Authorization=new("Bearer",token);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/api/admin/users")).StatusCode);
        foreach(var path in new[]{"api-keys","roles","metrics","nodes","audits","security-audits"})Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync("/api/admin/"+path)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,(await client.PutAsJsonAsync($"/api/admin/users/{target.Id}",new{isActive=true,isAdmin=false,monthlyRequestLimit=5})).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await client.PutAsJsonAsync($"/api/admin/users/{target.Id}",new{IsActive=false,IsAdmin=false,MonthlyRequestLimit=5})).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await client.PutAsJsonAsync($"/api/admin/users/{target.Id}",new{IsActive=true,IsAdmin=true,MonthlyRequestLimit=5})).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await client.PostAsJsonAsync("/api/admin/roles",new{name="Escalate",kind="Other",permissions=new[]{"users.view"},revision=0})).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer",jwt.GenerateToken(root));
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync("/api/admin/roles",new{name="Bad",kind="SuperAdmin",permissions=new[]{"roles.manage"},revision=0})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync("/api/admin/roles",new{name="Bad",kind="Other",permissions=new[]{"unknown"},revision=0})).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await client.DeleteAsync($"/api/admin/roles/{role.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await client.PutAsJsonAsync($"/api/admin/memberships/{root.Id}",new{roleId=(Guid?)null,expectedRoleId=Guid.Parse("11111111-1111-4111-8111-111111111111")})).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await client.PutAsJsonAsync($"/api/admin/roles/{role.Id}",new{name="Support",kind="Other",permissions=new[]{"usage.view"},revision=1})).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await client.PutAsJsonAsync($"/api/admin/roles/{role.Id}",new{name="Support",kind="Other",permissions=new[]{"users.view"},revision=1})).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer",token);
        Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync("/api/admin/users")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/api/admin/metrics")).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer",jwt.GenerateToken(root));
        Assert.Equal(HttpStatusCode.NoContent,(await client.PutAsJsonAsync($"/api/admin/memberships/{limited.Id}",new{roleId=(Guid?)null,expectedRoleId=role.Id})).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,(await client.DeleteAsync($"/api/admin/roles/{role.Id}")).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer",token);
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/admin/access")).StatusCode);
        await using(var db=Db())Assert.Equal(3,await db.AdminSecurityAudits.CountAsync());
    }
}
