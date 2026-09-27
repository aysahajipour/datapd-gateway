using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Controllers;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace DataPdAI.Gateway.Tests;

public sealed class AdminAuthorizationTests
{
    [Fact]
    public async Task NormalUserJwt_AdminApiKeyEndpoint_IsForbidden()
    {
        var jwt = CreateJwtService();
        var user = CreateUser("user@example.com");
        var principal = CreatePrincipal(jwt.GenerateToken(user));
        var apiKeyService = new RecordingApiKeyService();
        var controller = CreateController(principal, apiKeyService);

        var result = await controller.CreateApiKey(
            new CreateApiKeyRequest { Name = "test" },
            CancellationToken.None);

        Assert.IsType<ForbidResult>(result);
        Assert.False(apiKeyService.CreateCalled);
    }

    [Fact]
    public async Task AdminJwt_AdminApiKeyEndpoint_IsAllowed()
    {
        var jwt = CreateJwtService();
        var admin = CreateUser(SecurityOptions.SystemAdminEmail);
        var principal = CreatePrincipal(jwt.GenerateToken(admin));
        var apiKeyService = new RecordingApiKeyService();
        var controller = CreateController(principal, apiKeyService);

        var result = await controller.CreateApiKey(
            new CreateApiKeyRequest { Name = "svc" },
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.True(apiKeyService.CreateCalled);
        Assert.NotNull(ok.Value);
    }

    [Fact]
    public async Task UnauthenticatedRequest_AdminApiKeyEndpoint_IsUnauthorized()
    {
        var apiKeyService = new RecordingApiKeyService();
        var controller = CreateController(new ClaimsPrincipal(), apiKeyService);

        var result = await controller.CreateApiKey(
            new CreateApiKeyRequest { Name = "svc" },
            CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(result);
        Assert.False(apiKeyService.CreateCalled);
    }

    [Fact]
    public void NormalRegistrationJwt_DoesNotContainAdminRole()
    {
        var jwt = CreateJwtService();
        var token = jwt.GenerateToken(CreateUser("user@example.com"));
        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.DoesNotContain(
            parsed.Claims,
            x => x.Type == ClaimTypes.Role && x.Value == SecurityOptions.AdminRole);
    }

    [Fact]
    public void SystemAdminJwt_ContainsAdminRole()
    {
        var jwt = CreateJwtService();
        var token = jwt.GenerateToken(CreateUser(SecurityOptions.SystemAdminEmail));
        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.Contains(
            parsed.Claims,
            x => x.Type == ClaimTypes.Role && x.Value == SecurityOptions.AdminRole);
    }

    private static AdminController CreateController(
        ClaimsPrincipal principal,
        IApiKeyService apiKeyService)
    {
        var controller = new AdminController(
            new StubUsageAnalyticsService(),
            new StubNodeMonitoringService(),
            new StubAdminService(),
            apiKeyService);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = principal
            }
        };

        return controller;
    }

    private static ClaimsPrincipal CreatePrincipal(string token)
    {
        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);
        return new ClaimsPrincipal(
            new ClaimsIdentity(parsed.Claims, "TestJwt"));
    }

    private static JwtService CreateJwtService()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "test-gateway-signing-key-that-is-long-enough!",
                ["Jwt:Issuer"] = "DataPdAI.Gateway",
                ["Jwt:Audience"] = "DataPdAI.Gateway.Admin",
                ["Jwt:DurationInMinutes"] = "15"
            })
            .Build();

        return new JwtService(configuration);
    }

    private static UserEntity CreateUser(string email) =>
        new()
        {
            Id = Guid.NewGuid(),
            Email = email,
            Name = "User",
            PasswordHash = "hash",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

    private sealed class RecordingApiKeyService : IApiKeyService
    {
        public bool CreateCalled { get; private set; }

        public Task<string> CreateAsync(Guid userId, string name, CancellationToken cancellationToken = default)
        {
            CreateCalled = true;
            return Task.FromResult("test-generated-key");
        }

        public Task<ApiKeyEntity?> ValidateAsync(string apiKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<ApiKeyEntity?>(null);

        public Task RevokeAsync(Guid apiKeyId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class StubAdminService : IAdminService
    {
        public IReadOnlyList<NodeStatusDto> GetNodes() => [];
        public GatewayMetricsDto GetMetrics() => new();
    }

    private sealed class StubNodeMonitoringService : INodeMonitoringService
    {
        public IReadOnlyList<NodeStatusDto> GetAll() => [];
        public IReadOnlyList<NodeStatusDto> GetHealthy() => [];
        public NodeStatusDto? Get(string name) => null;
    }

    private sealed class StubUsageAnalyticsService : IUsageAnalyticsService
    {
        public Task<object> GetSummaryAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<object>(new { });

        public Task<IReadOnlyList<UsageRecord>> GetRecentAsync(int limit, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<UsageRecord>>([]);

        public Task<object> GetByModelAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<object>(new { });

        public Task<object> GetByNodeAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<object>(new { });

        public Task<object> GetDailyUsageAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<object>(new { });
    }
}
