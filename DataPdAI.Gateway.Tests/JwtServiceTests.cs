using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Configuration;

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

        var service = new DataPdAI.Gateway.Services.JwtService(configuration);
        var token = service.GenerateToken(new DataPdAI.Gateway.Persistence.Entities.UserEntity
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

        var service = new DataPdAI.Gateway.Services.JwtService(configuration);
        var token = service.GenerateToken(new DataPdAI.Gateway.Persistence.Entities.UserEntity
        {
            Id = Guid.NewGuid(),
            Email = "admin@example.com"
        });

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.True(jwt.ValidTo - DateTime.UtcNow < TimeSpan.FromHours(1));
    }
}
