using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace DataPdAI.Gateway.Tests;

public sealed class JwtServiceTests
{
    [Fact]
    public void GenerateToken_UsesConfiguredShortLifetime()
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

        var service = new JwtService(configuration);
        var token = service.GenerateToken(new UserEntity
        {
            Id = Guid.NewGuid(),
            Email = "admin@example.com"
        });

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        var lifetime = jwt.ValidTo - jwt.ValidFrom;
        Assert.True(lifetime <= TimeSpan.FromMinutes(16));
        Assert.True(lifetime >= TimeSpan.FromMinutes(14));
        Assert.Equal("DataPdAI.Gateway", jwt.Issuer);
    }

    [Fact]
    public void GenerateToken_DefaultIsNotSevenDays_WhenConfigMissing()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "test-gateway-signing-key-that-is-long-enough!",
                ["Jwt:Issuer"] = "DataPdAI.Gateway",
                ["Jwt:Audience"] = "DataPdAI.Gateway.Admin"
            })
            .Build();

        var service = new JwtService(configuration);
        var token = service.GenerateToken(new UserEntity
        {
            Id = Guid.NewGuid(),
            Email = "admin@example.com"
        });

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.True(jwt.ValidTo - DateTime.UtcNow < TimeSpan.FromHours(1));
    }

    [Fact]
    public void GenerateToken_AddsAdminRole_ForSystemAdmin()
    {
        var configuration = CreateConfiguration("test-gateway-signing-key-that-is-long-enough!");
        var service = new JwtService(configuration);

        var token = service.GenerateToken(new UserEntity
        {
            Id = Guid.NewGuid(),
            Email = SecurityOptions.SystemAdminEmail
        });

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.Contains(jwt.Claims, x => x.Type == ClaimTypes.Role && x.Value == SecurityOptions.AdminRole);
    }

    [Fact]
    public void GenerateToken_DoesNotAddAdminRole_ForNormalUser()
    {
        var configuration = CreateConfiguration("test-gateway-signing-key-that-is-long-enough!");
        var service = new JwtService(configuration);

        var token = service.GenerateToken(new UserEntity
        {
            Id = Guid.NewGuid(),
            Email = "user@example.com"
        });

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.DoesNotContain(jwt.Claims, x => x.Type == ClaimTypes.Role);
    }

    [Fact]
    public void JwtKeyValidator_RejectsShortKey()
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => JwtKeyValidator.Validate("short-key", isDevelopment: false));

        Assert.Contains("at least", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void JwtKeyValidator_RejectsProductionPlaceholder()
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => JwtKeyValidator.Validate("DEV_ONLY_CHANGE_ME_32CHARS_MINIMUM_KEY!!", isDevelopment: false));

        Assert.Contains("non-placeholder", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void JwtKeyValidator_AllowsDevelopmentPlaceholder_WhenLongEnough()
    {
        JwtKeyValidator.Validate("DEV_ONLY_CHANGE_ME_32CHARS_MINIMUM_KEY!!", isDevelopment: true);
    }

    [Fact]
    public void GenerateToken_RejectsProductionPlaceholder()
    {
        var configuration = CreateConfiguration("DEV_ONLY_CHANGE_ME_32CHARS_MINIMUM_KEY!!");
        var service = new JwtService(configuration, new ProductionHostEnvironment());

        Assert.Throws<InvalidOperationException>(
            () => service.GenerateToken(new UserEntity
            {
                Id = Guid.NewGuid(),
                Email = "user@example.com"
            }));
    }

    private static IConfiguration CreateConfiguration(string key) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = key,
                ["Jwt:Issuer"] = "DataPdAI.Gateway",
                ["Jwt:Audience"] = "DataPdAI.Gateway.Admin",
                ["Jwt:DurationInMinutes"] = "15"
            })
            .Build();
}

internal sealed class ProductionHostEnvironment : IHostEnvironment
{
    public string EnvironmentName { get; set; } = Environments.Production;
    public string ApplicationName { get; set; } = "DataPdAI.Gateway.Tests";
    public string ContentRootPath { get; set; } = ".";
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
