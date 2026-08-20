using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Services;
using Microsoft.Extensions.Configuration;

namespace DataPdAI.Gateway.Tests;

public sealed class AdminRoleJwtTests
{
    [Fact]
    public void AdminEmail_ReceivesAdminRoleClaim()
    {
        var jwt = CreateJwt(adminEmail: "admin@example.com");
        var token = jwt.GenerateToken(User("admin@example.com"));
        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.Contains(
            parsed.Claims,
            c => c.Type == ClaimTypes.Role && c.Value == SecurityOptions.AdminRole);
    }

    [Fact]
    public void NonAdminEmail_DoesNotReceiveAdminRoleClaim()
    {
        var jwt = CreateJwt(adminEmail: "admin@example.com");
        var token = jwt.GenerateToken(User("user@example.com"));
        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.DoesNotContain(
            parsed.Claims,
            c => c.Type == ClaimTypes.Role && c.Value == SecurityOptions.AdminRole);
    }

    private static UserEntity User(string email) => new()
    {
        Id = Guid.NewGuid(),
        Email = email,
        Name = "User",
        PasswordHash = "hash",
        IsActive = true,
        CreatedAt = DateTime.UtcNow
    };

    private static JwtService CreateJwt(string adminEmail)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "test-gateway-signing-key-that-is-long-enough!",
                ["Jwt:Issuer"] = "DataPdAI.Gateway",
                ["Jwt:Audience"] = "DataPdAI.Client",
                ["Jwt:DurationInMinutes"] = "60",
                ["Security:AdminEmails:0"] = adminEmail
            })
            .Build();
        return new JwtService(configuration);
    }
}
