using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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
public sealed class FeatureUsageTests:IAsyncLifetime
{
 private readonly PostgreSqlContainer postgres=new PostgreSqlBuilder().WithImage("postgres:16-alpine").Build();
 private GatewayDbContext Db()=>new(new DbContextOptionsBuilder<GatewayDbContext>().UseNpgsql(postgres.GetConnectionString()).Options);
 public async Task InitializeAsync(){await postgres.StartAsync();await using var db=Db();await db.Database.MigrateAsync();}
 public Task DisposeAsync()=>postgres.DisposeAsync().AsTask();
 private sealed class Factory(Dictionary<string,string?> config):WebApplicationFactory<Program>{protected override IHost CreateHost(IHostBuilder b){b.ConfigureHostConfiguration(c=>c.AddInMemoryCollection(config));return base.CreateHost(b);}}
 [Fact]
 public async Task Trusted_ingestion_is_idempotent_private_and_reports_correct_denominators()
 {
  const string key="feature-tests-only-secret-12345678901234567890";
  var root=new UserEntity{Id=Guid.NewGuid(),Name="root",IsAdmin=true};var user=new UserEntity{Id=Guid.NewGuid(),Name="user"};
  var viewer=new UserEntity{Id=Guid.NewGuid(),Name="hardware",IsAdmin=true};var role=new AdminRoleEntity{Name="Hardware",PermissionsJson="[\"monitoring.view\"]"};
  await using(var db=Db()){db.Users.AddRange(root,user,viewer);db.AdminRoles.Add(role);db.AdminMemberships.AddRange(new(){UserId=root.Id,RoleId=Guid.Parse("11111111-1111-4111-8111-111111111111")},new(){UserId=viewer.Id,RoleId=role.Id});await db.SaveChangesAsync();}
  var config=new Dictionary<string,string?>{["Jwt:Key"]="feature-tests-only-jwt-12345678901234567890123456789",["Jwt:Issuer"]="DataPdAI.Gateway",["Jwt:Audience"]="DataPdAI.Gateway",["ConnectionStrings:GatewayDatabase"]=postgres.GetConnectionString(),["RateLimit:Enabled"]="false",["ApiKey:Enabled"]="true",["Otp:Enabled"]="false",["Sms:Enabled"]="false",["FeatureTelemetry:Key"]=key};
  await using var factory=new Factory(config).WithWebHostBuilder(b=>{b.UseEnvironment("Development");b.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(config));});using var client=factory.CreateClient();var jwt=new JwtService(new ConfigurationBuilder().AddInMemoryCollection(config).Build());
  var request=new{requestId=Guid.NewGuid(),events=new[]{new{feature="chat",outcome="success",durationMs=1000},new{feature="math",outcome="success",durationMs=0}}};
  Assert.Equal(HttpStatusCode.Unauthorized,(await client.PostAsJsonAsync("/api/telemetry/features",request)).StatusCode);
  client.DefaultRequestHeaders.Add("X-Feature-Telemetry-Key",key);client.DefaultRequestHeaders.Authorization=new("Bearer",jwt.GenerateToken(user));
  Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync("/api/math/calculate",new[]{"invalid array"})).StatusCode);
  (await client.PostAsJsonAsync("/api/telemetry/features",request)).EnsureSuccessStatusCode();(await client.PostAsJsonAsync("/api/telemetry/features",request)).EnsureSuccessStatusCode();
  Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync("/api/telemetry/features",new{requestId=Guid.NewGuid(),events=new[]{new{feature="invented",outcome="success",durationMs=1}}})).StatusCode);
  Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync("/api/admin/usage/features")).StatusCode);
  client.DefaultRequestHeaders.Authorization=null;
  Assert.Equal(HttpStatusCode.Unauthorized,(await client.PostAsJsonAsync("/api/math/calculate",new[]{"invalid array"})).StatusCode);
  (await client.PostAsJsonAsync("/api/telemetry/features",new{requestId=Guid.NewGuid(),events=new[]{new{feature="calculator",outcome="failed",durationMs=2000}}})).EnsureSuccessStatusCode();
  client.DefaultRequestHeaders.Authorization=new("Bearer",jwt.GenerateToken(viewer));Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync("/api/admin/usage/features")).StatusCode);
  client.DefaultRequestHeaders.Authorization=new("Bearer",jwt.GenerateToken(root));Assert.Equal(HttpStatusCode.BadRequest,(await client.GetAsync("/api/admin/usage/features?days=999")).StatusCode);
  var report=await client.GetFromJsonAsync<JsonElement>("/api/admin/usage/features?days=7");Assert.Equal(2,report.GetProperty("primaryTotal").GetInt32());Assert.Equal(1,report.GetProperty("uniqueUsers").GetInt32());
  var rows=report.GetProperty("features").EnumerateArray().ToDictionary(x=>x.GetProperty("feature").GetString()!);
  Assert.Equal(50,rows["chat"].GetProperty("requestPercent").GetDouble());Assert.Equal(100,rows["math"].GetProperty("requestPercent").GetDouble());Assert.Equal(1,rows["calculator"].GetProperty("guestRequests").GetInt32());Assert.Equal(2,report.GetProperty("daily").GetArrayLength());Assert.Equal(2,report.GetProperty("unavailable").GetArrayLength());
  await using(var db=Db()){Assert.Equal(3,await db.FeatureUsageEvents.CountAsync());Assert.Equal(2,await db.FeatureUsageEvents.CountAsync(e=>e.UserId==user.Id));db.FeatureUsageEvents.Add(new(){RequestId=Guid.NewGuid(),Feature="chat",Outcome="success",Timestamp=DateTime.UtcNow.AddDays(-40)});await db.SaveChangesAsync();}
  report=await client.GetFromJsonAsync<JsonElement>("/api/admin/usage/features?days=7");Assert.Equal(2,report.GetProperty("primaryTotal").GetInt32());
 }
}
