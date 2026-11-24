using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using System.Text.Json;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Controllers;
using DataPdAI.Gateway.Middleware;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Persistence.Repositories;
using DataPdAI.Gateway.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Testcontainers.PostgreSql;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Hosting;

namespace DataPdAI.Gateway.Tests;

public sealed class AdminPanelTests : IAsyncLifetime
{
    private sealed class Factory(Dictionary<string, string?> config) : WebApplicationFactory<Program>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(c => c.AddInMemoryCollection(config));
            return base.CreateHost(builder);
        }
    }
    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder().WithImage("postgres:16-alpine").Build();
    public async Task InitializeAsync() { await postgres.StartAsync(); await using var db = Db(); await db.Database.MigrateAsync(); }
    public Task DisposeAsync() => postgres.DisposeAsync().AsTask();
    private GatewayDbContext Db() => new(new DbContextOptionsBuilder<GatewayDbContext>().UseNpgsql(postgres.GetConnectionString()).Options);
    private static JwtService Jwt() => new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Jwt:Key"] = "admin-tests-only-key-not-used-outside-tests-12345"
    }).Build());
    private static DefaultHttpContext Context(Guid user, bool admin = false)
    {
        var ctx = new DefaultHttpContext(); ctx.Response.Body = new MemoryStream();
        ctx.User = new ClaimsPrincipal(new ClaimsIdentity(new[] {
            new Claim(ClaimTypes.NameIdentifier,user.ToString()), new Claim(ClaimTypes.Role,admin ? "Admin" : "User")
        }, "tests"));
        ctx.Request.Headers.Authorization = "Bearer test.user.signature";
        ctx.Request.Path = "/v1/chat/completions"; return ctx;
    }
    private async Task<UserEntity> Seed(int? limit = null, bool active = true)
    {
        await using var db = Db(); var user = new UserEntity { Id = Guid.NewGuid(), Name = "کاربر آزمایشی", MonthlyRequestLimit = limit, IsActive = active };
        db.Users.Add(user); await db.SaveChangesAsync(); return user;
    }
    [Fact]
    public async Task Http_pipeline_enforces_admin_role_and_disabled_sessions()
    {
        var ordinary = await Seed();
        var phoneAdmin = await Seed();
        var admin = await Seed();
        await using (var db = Db())
        {
            await db.Users.Where(u => u.Id == admin.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.Email, SecurityOptions.SystemAdminEmail));
            admin.Email = SecurityOptions.SystemAdminEmail;
        }
        var config = new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "admin-tests-only-key-not-used-outside-tests-12345",
            ["Security:AdminUserIds:0"] = phoneAdmin.Id.ToString(),
            ["Jwt:Issuer"] = "DataPdAI.Gateway",
            ["Jwt:Audience"] = "DataPdAI.Gateway",
            ["ConnectionStrings:GatewayDatabase"] = postgres.GetConnectionString(),
            ["RateLimit:Enabled"] = "false",
            ["ApiKey:Enabled"] = "false",
            ["Otp:Enabled"] = "false",
            ["Sms:Enabled"] = "false"
        };
        await using var factory = new Factory(config).WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development");
            b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(config));
        });
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/users")).StatusCode);
        var phoneJwt = new JwtService(new ConfigurationBuilder().AddInMemoryCollection(config).Build());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", phoneJwt.GenerateToken(phoneAdmin));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/admin/users")).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Jwt().GenerateToken(ordinary));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/users")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/session")).StatusCode);
        // Existing, valid phone sessions receive a database promotion without re-login.
        await using (var db = Db()) await db.Users.Where(u => u.Id == ordinary.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsAdmin, true));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/admin/users")).StatusCode);
        await using (var db = Db()) await db.Users.Where(u => u.Id == ordinary.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsAdmin, false));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/users")).StatusCode);
        await using (var db = Db()) await db.Users.Where(u => u.Id == ordinary.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/session")).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Jwt().GenerateToken(admin));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/admin/users")).StatusCode);
        await using (var db = Db()) await db.Users.Where(u => u.Id == admin.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.Email, "former@example.test"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/users")).StatusCode);
    }
    [Fact]
    public void All_admin_user_actions_require_admin_role()
    {
        var attribute = (AuthorizeAttribute)Attribute.GetCustomAttribute(typeof(AdminUsersController), typeof(AuthorizeAttribute))!;
        Assert.Equal(SecurityOptions.AdminRole, attribute.Roles);
    }
    [Fact]
    public async Task Summary_counts_all_records_beyond_dashboard_page_limit()
    {
        await using var db = Db();
        var users = Enumerable.Range(0, 1001).Select(i => new UserEntity
        {
            Id = Guid.NewGuid(), Name = $"summary-{i}", IsActive = true,
            UsageMonth = AdminUsersController.CurrentMonth, MonthlyRequests = 2
        }).ToArray();
        db.Users.AddRange(users);
        db.UserSubscriptions.Add(new UserSubscriptionEntity
        {
            UserId = users[0].Id, PlanId = "plus", PlanName = "Plus",
            StartsAt = DateTime.UtcNow.AddDays(-1), ExpiresAt = DateTime.UtcNow.AddDays(1)
        });
        db.SubscriptionOrders.Add(new SubscriptionOrderEntity
        {
            UserId = users[0].Id, RequestId = Guid.NewGuid(), PlanId = "plus", PlanName = "Plus"
        });
        await db.SaveChangesAsync();
        var result = Assert.IsType<OkObjectResult>(await new AdminUsersController(db, Jwt()).Summary(default));
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(result.Value));
        Assert.Equal(1001, json.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(1, json.RootElement.GetProperty("activeSubscriptions").GetInt32());
        var billing = Assert.IsType<OkObjectResult>(await new AdminBillingController(db).Summary(default));
        using var billingJson = JsonDocument.Parse(JsonSerializer.Serialize(billing.Value));
        Assert.Equal(1, billingJson.RootElement.GetProperty("pendingOrders").GetInt32());
        Assert.Equal(2002, json.RootElement.GetProperty("monthlyRequests").GetInt64());
    }
    [Fact]
    public async Task Alert_follow_up_requires_an_active_manager_and_is_persisted()
    {
        var actor = await Seed();
        await using var db = Db();
        await db.Users.Where(u => u.Id == actor.Id).ExecuteUpdateAsync(set => set.SetProperty(u => u.IsAdmin, true));
        var alertId = new string('a', 64);
        var controller = new AdminAlertsController(db)
        {
            ControllerContext = new ControllerContext { HttpContext = Context(actor.Id, true) }
        };
        Assert.IsType<BadRequestObjectResult>(await controller.Update("invalid", new("resolved", "done", actor.Id), default));
        Assert.IsType<BadRequestObjectResult>(await controller.Update(alertId, new("resolved", "", actor.Id), default));
        Assert.IsType<NoContentResult>(await controller.Update(alertId, new("investigating", "در حال بررسی", actor.Id), default));
        var state = Assert.IsType<OkObjectResult>(await controller.State(alertId, default));
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(state.Value));
        var current = json.RootElement.GetProperty("states").GetProperty(alertId);
        Assert.Equal("investigating", current.GetProperty("status").GetString());
        Assert.Equal("در حال بررسی", current.GetProperty("note").GetString());
        Assert.True(await db.AdminSecurityAudits.AnyAsync(a => a.Action == "alert.update" && a.Target == alertId));
    }
    [Fact]
    public async Task Executive_reports_use_database_totals_and_escape_spreadsheet_formulas()
    {
        await using var db = Db();
        var user = new UserEntity { Id = Guid.NewGuid(), Name = "=HYPERLINK(\"https://invalid.test\")" };
        db.Users.Add(user);
        db.SubscriptionOrders.Add(new SubscriptionOrderEntity { UserId = user.Id, RequestId = Guid.NewGuid(),
            PlanId = "plus", PlanName = "Plus", PriceToman = 290000, Status = "Approved", ReviewedAt = DateTime.UtcNow });
        db.FeatureUsageEvents.Add(new FeatureUsageEntity { RequestId = Guid.NewGuid(), Feature = "chat",
            Outcome = "success", Timestamp = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var reports = new AdminReportsController(db);
        var summary = Assert.IsType<OkObjectResult>(await reports.Summary(30));
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(summary.Value));
        Assert.Equal(1, json.RootElement.GetProperty("registrations").GetInt32());
        Assert.Equal(290000, json.RootElement.GetProperty("approvedRevenueToman").GetInt64());
        Assert.Equal(1, json.RootElement.GetProperty("primaryRequests").GetInt32());
        var csv = Assert.IsType<FileContentResult>(await reports.UsersCsv(30));
        var body = System.Text.Encoding.UTF8.GetString(csv.FileContents);
        Assert.StartsWith("\uFEFF", body);
        Assert.Contains("'=HYPERLINK", body);
        Assert.IsType<BadRequestObjectResult>(await reports.Summary(2));
    }
    [Fact]
    public async Task Search_never_exposes_passwords_and_rejects_invalid_pages()
    {
        var user = await Seed(); await using var db = Db();
        var controller = new AdminUsersController(db, Jwt());
        var result = Assert.IsType<OkObjectResult>(await controller.List(search: "آزمایشی"));
        var json = JsonSerializer.Serialize(result.Value);
        Assert.Contains(user.Id.ToString(), json); Assert.DoesNotContain("Password", json);
        Assert.IsType<BadRequestObjectResult>(await controller.List(page: 0));
    }
    [Fact]
    public async Task Phone_search_normalizes_formats_without_breaking_filters_or_text_search()
    {
        var user = await Seed(); await using var db = Db();
        await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s
            .SetProperty(u => u.NormalizedPhone, "9352505353")
            .SetProperty(u => u.IsAdmin, true)
            .SetProperty(u => u.Email, "search935@example.invalid"));
        var controller = new AdminUsersController(db, Jwt());
        foreach (var search in new[] { "09352505353", "9352505353", "+989352505353", "00989352505353",
            "۰۹۳۵۲۵۰۵۳۵۳", "٠٩٣٥٢٥٠٥٣٥٣", "(+98) 935-250-5353", "93525", "search935@example.invalid", "آزمایشی" })
        {
            var result = Assert.IsType<OkObjectResult>(await controller.List(search: search, active: true, admin: true));
            Assert.Contains(user.Id.ToString(), JsonSerializer.Serialize(result.Value));
        }
        foreach (var search in new[] { "09111111111", "abc09352505353", "---" })
        {
            var result = Assert.IsType<OkObjectResult>(await controller.List(search: search));
            Assert.DoesNotContain(user.Id.ToString(), JsonSerializer.Serialize(result.Value));
        }
        var filtered = Assert.IsType<OkObjectResult>(await controller.List(search: "09352505353", admin: false));
        Assert.DoesNotContain(user.Id.ToString(), JsonSerializer.Serialize(filtered.Value));
    }
    [Fact]
    public async Task Settings_are_persisted_and_audited_but_self_disable_is_rejected()
    {
        var user = await Seed(); var actor = Guid.NewGuid(); await using var db = Db();
        var controller = new AdminUsersController(db, Jwt()) { ControllerContext = new ControllerContext { HttpContext = Context(actor, true) } };
        Assert.IsType<NoContentResult>(await controller.Update(user.Id, new(false, 12, false), default));
        var updated = await db.Users.FindAsync(user.Id); Assert.False(updated!.IsActive); Assert.Equal(12, updated.MonthlyRequestLimit);
        Assert.Single(await db.AdminAudits.Where(a => a.UserId == user.Id && a.ActorId == actor).ToListAsync());
        controller.ControllerContext.HttpContext = Context(user.Id, true);
        Assert.IsType<ConflictObjectResult>(await controller.Update(user.Id, new(false, 0, false), default));
        controller.ControllerContext.HttpContext = Context(actor);
        Assert.IsType<ForbidResult>(await controller.Update(user.Id, new(true, null, false), default));
    }
    [Fact]
    public async Task Admin_role_changes_are_persistent_audited_and_effective_on_new_tokens()
    {
        var user = await Seed(); var actor = Guid.NewGuid(); await using var db = Db();
        var jwt = Jwt();
        var controller = new AdminUsersController(db, jwt) { ControllerContext = new ControllerContext { HttpContext = Context(actor, true) } };
        Assert.IsType<NoContentResult>(await controller.Update(user.Id, new(true, null, true), default));
        var updated = await db.Users.FindAsync(user.Id); Assert.True(updated!.IsAdmin); Assert.True(jwt.IsAdminUser(updated));
        var token = new JwtSecurityTokenHandler().ReadJwtToken(jwt.GenerateToken(updated));
        Assert.Contains(token.Claims, c => c.Type == ClaimTypes.Role && c.Value == SecurityOptions.AdminRole);
        var audit = Assert.Single(await db.AdminAudits.Where(a => a.UserId == user.Id).ToListAsync());
        Assert.False(audit.PreviousAdmin); Assert.True(audit.Admin);
        controller.ControllerContext.HttpContext = Context(user.Id, true);
        Assert.IsType<ConflictObjectResult>(await controller.Update(user.Id, new(true, null, false), default));
    }
    [Fact]
    public async Task Audit_feed_and_api_key_inventory_are_safe_and_actionable()
    {
        var actor = await Seed(); var target = await Seed(); await using var db = Db();
        db.AdminAudits.Add(new AdminAuditEntity { ActorId = actor.Id, UserId = target.Id, PreviousActive = true, Active = false, PreviousAdmin = false, Admin = false });
        await db.SaveChangesAsync();
        var audits = Assert.IsType<OkObjectResult>(await new AdminAuditsController(db).List());
        var auditJson = JsonSerializer.Serialize(audits.Value);
        Assert.Contains(target.Id.ToString(), auditJson); Assert.Contains(actor.Id.ToString(), auditJson);

        var service = new ApiKeyService(new ApiKeyRepository(db));
        await service.CreateAsync(actor.Id, "integration");
        var keyController = new AdminApiKeysController(db, service);
        var listed = Assert.IsType<OkObjectResult>(await keyController.List(default));
        var json = JsonSerializer.Serialize(listed.Value);
        Assert.Contains("integration", json); Assert.DoesNotContain("KeyHash", json); Assert.DoesNotContain("sk_live_", json);
        var keyId = await db.ApiKeys.Select(k => k.Id).SingleAsync();
        Assert.IsType<NoContentResult>(await keyController.Revoke(keyId, default));
        Assert.False((await db.ApiKeys.FindAsync(keyId))!.IsActive);
    }
    [Fact]
    public async Task Concurrent_requests_cannot_exceed_quota()
    {
        var user = await Seed(3);
        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ =>
        {
            await using var db = Db(); var ctx = Context(user.Id);
            await new UserQuotaMiddleware(c => Task.CompletedTask).InvokeAsync(ctx, db);
            return ctx.Response.StatusCode;
        }));
        Assert.Equal(3, results.Count(x => x == 200)); Assert.Equal(9, results.Count(x => x == 429));
        await using var verify = Db(); Assert.Equal(3, (await verify.Users.FindAsync(user.Id))!.MonthlyRequests);
    }
    [Fact]
    public async Task New_month_resets_counter_and_zero_blocks()
    {
        var user = await Seed(1); await using var db = Db();
        await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.UsageMonth, 202001).SetProperty(u => u.MonthlyRequests, 99));
        var ctx = Context(user.Id); await new UserQuotaMiddleware(c => Task.CompletedTask).InvokeAsync(ctx, db); Assert.Equal(200, ctx.Response.StatusCode);
        var blocked = Context(user.Id); await new UserQuotaMiddleware(c => Task.CompletedTask).InvokeAsync(blocked, db); Assert.Equal(429, blocked.Response.StatusCode);
        await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.MonthlyRequestLimit, 0));
        var zero = Context(user.Id); await new UserQuotaMiddleware(c => Task.CompletedTask).InvokeAsync(zero, db); Assert.Equal(429, zero.Response.StatusCode);
    }
    [Fact]
    public async Task Inactive_and_unauthenticated_tokens_never_reach_inference()
    {
        var user = await Seed(active: false); await using var db = Db(); var called = false;
        var middleware = new UserQuotaMiddleware(c => { called = true; return Task.CompletedTask; });
        await middleware.InvokeAsync(Context(user.Id), db); Assert.False(called);
        var ctx = Context(user.Id); ctx.User = new ClaimsPrincipal(); await middleware.InvokeAsync(ctx, db);
        Assert.Equal(401, ctx.Response.StatusCode); Assert.False(called);
    }
}
