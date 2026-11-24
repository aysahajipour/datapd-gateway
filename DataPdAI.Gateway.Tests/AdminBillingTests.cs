using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using DataPdAI.Gateway.Controllers;
using DataPdAI.Gateway.Middleware;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;
namespace DataPdAI.Gateway.Tests;
public sealed class AdminBillingTests:IAsyncLifetime
{
 private readonly PostgreSqlContainer postgres=new PostgreSqlBuilder().WithImage("postgres:16-alpine").Build();
 private GatewayDbContext Db()=>new(new DbContextOptionsBuilder<GatewayDbContext>().UseNpgsql(postgres.GetConnectionString()).Options);
 public async Task InitializeAsync(){await postgres.StartAsync();await using var db=Db();await db.Database.MigrateAsync();}
 public Task DisposeAsync()=>postgres.DisposeAsync().AsTask();
 [Fact]
 public async Task Sales_assignment_is_audited_and_new_orders_keep_the_assigned_owner()
 {
  var actor=Guid.NewGuid();var rep=new UserEntity{Id=Guid.NewGuid(),Name="کارشناس فروش"};var customer=new UserEntity{Id=Guid.NewGuid(),Name="مشتری"};
  await using(var seed=Db()){
   var role=new AdminRoleEntity{Name="کارشناس فروش",Kind="Other",PermissionsJson="[\"users.view\",\"subscriptions.view\"]"};
   seed.Users.AddRange(rep,customer);seed.AdminRoles.Add(role);seed.AdminMemberships.Add(new(){UserId=rep.Id,RoleId=role.Id});await seed.SaveChangesAsync();
  }
  await using var db=Db();
  var sales=new AdminSalesController(db){ControllerContext=new ControllerContext{HttpContext=new DefaultHttpContext{User=new(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,actor.ToString())},"test"))}}};
  Assert.IsType<NoContentResult>(await sales.Assign(customer.Id,new(rep.Id,null),default));
  Assert.IsType<ConflictObjectResult>(await sales.Assign(customer.Id,new(null,null),default));
  Assert.Equal(rep.Id,(await db.Users.FindAsync(customer.Id))!.SalesOwnerId);
  Assert.True(await db.AdminSecurityAudits.AnyAsync(a=>a.Action=="sales.assign"&&a.Target==customer.Id.ToString()));
  var billing=new BillingController(db){ControllerContext=new ControllerContext{HttpContext=new DefaultHttpContext{User=new(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,customer.Id.ToString())},"test"))}}};
  Assert.IsType<OkObjectResult>(await billing.Order(new("plus",Guid.NewGuid(),1)));
  var order=await db.SubscriptionOrders.SingleAsync(o=>o.UserId==customer.Id);
  Assert.Equal(rep.Id,order.SalesOwnerId);
  order.Status="Approved";await db.SaveChangesAsync();
  var report=Assert.IsType<OkObjectResult>(await sales.Report(default));
  using var json=JsonDocument.Parse(JsonSerializer.Serialize(report.Value));
  var person=Assert.Single(json.RootElement.GetProperty("people").EnumerateArray());
  Assert.Equal(1,person.GetProperty("assignedCustomers").GetInt32());
  Assert.Equal(1,person.GetProperty("approvedOrders").GetInt32());
  Assert.Equal(290000,person.GetProperty("approvedRevenueToman").GetInt64());
 }
 private sealed class Factory(Dictionary<string,string?> config):WebApplicationFactory<Program>{protected override IHost CreateHost(IHostBuilder b){b.ConfigureHostConfiguration(c=>c.AddInMemoryCollection(config));return base.CreateHost(b);}}
 [Fact]
 public async Task Purchase_review_persistence_permissions_expiry_and_deletion_are_enforced()
 {
  var root=new UserEntity{Id=Guid.NewGuid(),Name="root",IsAdmin=true};var customer=new UserEntity{Id=Guid.NewGuid(),Name="customer",MonthlyRequestLimit=0};
  var limited=new UserEntity{Id=Guid.NewGuid(),Name="viewer",IsAdmin=true};var viewRole=new AdminRoleEntity{Name="Viewer",PermissionsJson="[\"users.view\",\"subscriptions.view\"]"};
  await using(var db=Db()){db.Users.AddRange(root,customer,limited,new(){Id=Guid.NewGuid(),Name="Gateway System",Email="system@gateway.local"});db.AdminRoles.Add(viewRole);db.AdminMemberships.AddRange(new(){UserId=root.Id,RoleId=Guid.Parse("11111111-1111-4111-8111-111111111111")},new(){UserId=limited.Id,RoleId=viewRole.Id});await db.SaveChangesAsync();}
  var config=new Dictionary<string,string?>{["Jwt:Key"]="billing-tests-only-key-12345678901234567890123456789",["Jwt:Issuer"]="DataPdAI.Gateway",["Jwt:Audience"]="DataPdAI.Gateway",["ConnectionStrings:GatewayDatabase"]=postgres.GetConnectionString(),["RateLimit:Enabled"]="false",["ApiKey:Enabled"]="false",["Otp:Enabled"]="false",["Sms:Enabled"]="false"};
  config["ApiKey:Enabled"]="true";
  await using var factory=new Factory(config).WithWebHostBuilder(b=>{b.UseEnvironment("Development");b.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(config));});
  using var client=factory.CreateClient();var jwt=new JwtService(new ConfigurationBuilder().AddInMemoryCollection(config).Build());
  var plans=await client.GetFromJsonAsync<JsonElement>("/api/billing/plans");Assert.Equal(3,plans.GetProperty("items").GetArrayLength());
  client.DefaultRequestHeaders.Authorization=new("Bearer",jwt.GenerateToken(customer));
  Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync("/api/admin/billing/plans")).StatusCode);
  Assert.Equal(HttpStatusCode.Conflict,(await client.PostAsJsonAsync("/api/billing/orders",new{planId="plus",requestId=Guid.NewGuid(),planRevision=99})).StatusCode);
  var request=new{planId="plus",requestId=Guid.NewGuid(),planRevision=1};
  var created=await client.PostAsJsonAsync("/api/billing/orders",request);created.EnsureSuccessStatusCode();var order=await created.Content.ReadFromJsonAsync<JsonElement>();var id=order.GetProperty("id").GetGuid();
  var retry=await client.PostAsJsonAsync("/api/billing/orders",request);Assert.Equal(id,(await retry.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
  Assert.Equal(HttpStatusCode.Conflict,(await client.PostAsJsonAsync("/api/billing/orders",new{planId="pro",requestId=Guid.NewGuid(),planRevision=1})).StatusCode);
  Assert.False((await client.GetFromJsonAsync<JsonElement>("/api/billing/me")).GetProperty("active").GetBoolean());
  client.DefaultRequestHeaders.Authorization=new("Bearer",jwt.GenerateToken(limited));
  Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync("/api/admin/reports/summary?days=30")).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/api/admin/sales/report")).StatusCode);
  Assert.Equal(HttpStatusCode.Forbidden,(await client.PutAsJsonAsync($"/api/admin/sales/assign/{customer.Id}",new{ownerId=limited.Id,expectedOwnerId=(Guid?)null})).StatusCode);
  Assert.Equal(HttpStatusCode.Forbidden,(await client.PutAsJsonAsync($"/api/admin/billing/orders/{id}",new{approve=true,reason="verified",paymentReference="ref1"})).StatusCode);
  Assert.Equal(HttpStatusCode.Forbidden,(await client.DeleteAsync($"/api/admin/users/{customer.Id}")).StatusCode);
  client.DefaultRequestHeaders.Authorization=new("Bearer",jwt.GenerateToken(root));
  await using(var db=Db()){
   var system=await db.Users.SingleAsync(u=>u.Email=="system@gateway.local");
   Assert.False(system.IsAdmin);
   Assert.Equal(HttpStatusCode.NoContent,(await client.PutAsJsonAsync($"/api/admin/users/{system.Id}",new{isActive=true,isAdmin=true,monthlyRequestLimit=(int?)null})).StatusCode);
   Assert.Equal(HttpStatusCode.Conflict,(await client.PutAsJsonAsync($"/api/admin/memberships/{system.Id}",new{roleId=(Guid?)null,expectedRoleId=(Guid?)null})).StatusCode);
   Assert.False((await db.Users.AsNoTracking().SingleAsync(u=>u.Id==system.Id)).IsAdmin);
  }
  Assert.Equal(HttpStatusCode.BadRequest,(await client.PutAsJsonAsync($"/api/admin/billing/orders/{id}",new{approve=true,reason="verified",paymentReference=""})).StatusCode);
  (await client.PutAsJsonAsync($"/api/admin/billing/orders/{id}",new{approve=true,reason="verified",paymentReference="ref1"})).EnsureSuccessStatusCode();
  var listed=(await client.GetFromJsonAsync<JsonElement>("/api/admin/users?search=customer")).GetProperty("items")[0];
  Assert.Equal("Active",listed.GetProperty("subscription").GetProperty("status").GetString());
  Assert.Equal("پلاس",listed.GetProperty("subscription").GetProperty("planName").GetString());
  Assert.Equal(1000,listed.GetProperty("effectiveMonthlyRequestLimit").GetInt32());
  Assert.Equal(HttpStatusCode.Conflict,(await client.PutAsJsonAsync($"/api/admin/billing/orders/{id}",new{approve=true,reason="verified",paymentReference="ref1"})).StatusCode);
  await using(var db=Db()){
   var sub=await db.UserSubscriptions.FindAsync(customer.Id);Assert.Equal("plus",sub!.PlanId);Assert.Equal(1000,sub.MonthlyRequestLimit);Assert.True(BillingController.Active(sub));Assert.False((await db.Users.FindAsync(customer.Id))!.IsAdmin);
   var context=new DefaultHttpContext();context.User=new(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,customer.Id.ToString())},"test"));context.Request.Path="/v1/chat/completions";context.Request.Headers.Authorization="Bearer a.b.c";context.Response.Body=new MemoryStream();
   await new UserQuotaMiddleware(_=>Task.CompletedTask).InvokeAsync(context,db);Assert.Equal(200,context.Response.StatusCode);
   sub.ExpiresAt=DateTime.UtcNow.AddSeconds(-1);await db.SaveChangesAsync();context.Response.StatusCode=200;
   await new UserQuotaMiddleware(_=>Task.CompletedTask).InvokeAsync(context,db);Assert.Equal(429,context.Response.StatusCode);
  }
  var update=new{planId="pro",expiresAt=DateTimeOffset.UtcNow.AddDays(30),expectedRevision=1,reason="manual upgrade",cancel=false};
  var expired=(await client.GetFromJsonAsync<JsonElement>("/api/admin/users?search=customer")).GetProperty("items")[0];
  Assert.Equal("Expired",expired.GetProperty("subscription").GetProperty("status").GetString());
  Assert.Equal(0,expired.GetProperty("effectiveMonthlyRequestLimit").GetInt32());
  (await client.PutAsJsonAsync($"/api/admin/billing/subscriptions/{customer.Id}",update)).EnsureSuccessStatusCode();
  Assert.Equal(HttpStatusCode.Conflict,(await client.PutAsJsonAsync($"/api/admin/billing/subscriptions/{customer.Id}",update)).StatusCode);
  Assert.Equal(HttpStatusCode.Conflict,(await client.DeleteAsync($"/api/admin/users/{root.Id}")).StatusCode);
  var customerToken=jwt.GenerateToken(customer);
  Assert.Equal(HttpStatusCode.NoContent,(await client.DeleteAsync($"/api/admin/users/{customer.Id}")).StatusCode);
  client.DefaultRequestHeaders.Authorization=new("Bearer",customerToken);Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/billing/me")).StatusCode);
  // Even an accidental legacy IsActive toggle cannot resurrect a deleted account.
  await using(var db=Db())await db.Users.Where(u=>u.Id==customer.Id).ExecuteUpdateAsync(s=>s.SetProperty(u=>u.IsActive,true));
  Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/billing/me")).StatusCode);
  await using(var db=Db())await db.Users.Where(u=>u.Id==customer.Id).ExecuteUpdateAsync(s=>s.SetProperty(u=>u.IsActive,false));
  await using(var db=Db()){var user=await db.Users.FindAsync(customer.Id);Assert.NotNull(user!.DeletedAt);Assert.False(user.IsActive);Assert.True((await db.UserSubscriptions.FindAsync(customer.Id))!.IsCancelled);Assert.Equal("Approved",(await db.SubscriptionOrders.FindAsync(id))!.Status);Assert.True(await db.AdminSecurityAudits.AnyAsync(a=>a.Action=="order.approve"&&a.Target==id.ToString()));Assert.True(await db.AdminSecurityAudits.AnyAsync(a=>a.Action=="user.delete"&&a.Target==customer.Id.ToString()));}
 }
}
