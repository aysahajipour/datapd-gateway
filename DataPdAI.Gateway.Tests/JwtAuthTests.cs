using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace DataPdAI.Gateway.Tests;

public sealed class JwtAuthTests
{
    private const string Key = "test-gateway-signing-key-that-is-long-enough!";
    private const string Issuer = "DataPdAI.Gateway";
    private const string Audience = "DataPdAI.Client";

    [Fact]
    public void GenerateToken_IsHmacSha256_WithIssuerAudienceAndExpiry()
    {
        var jwt = CreateJwt();
        var token = jwt.GenerateToken(User());
        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.Equal(SecurityAlgorithms.HmacSha256, parsed.SignatureAlgorithm);
        Assert.Equal(Issuer, parsed.Issuer);
        Assert.Contains(Audience, parsed.Audiences);
        Assert.True(parsed.ValidTo > DateTime.UtcNow.AddMinutes(30));
        Assert.Contains(parsed.Claims, c => c.Type.Contains("email", StringComparison.OrdinalIgnoreCase) && c.Value == "user@example.com");
    }

    [Fact]
    public void ValidToken_PassesValidation()
    {
        var token = CreateJwt().GenerateToken(User());
        var principal = Validate(token, ClockSkew.Zero());

        Assert.Equal("user@example.com", principal.FindFirst(ClaimTypes.Email)?.Value
            ?? principal.FindFirst(JwtRegisteredClaimNames.Email)?.Value);
    }

    [Fact]
    public void InvalidSignature_FailsValidation()
    {
        var token = CreateJwt().GenerateToken(User());
        var parameters = CreateParameters("different-signing-key-that-is-long-enough!");

        Assert.ThrowsAny<Exception>(() =>
            new JwtSecurityTokenHandler().ValidateToken(token, parameters, out _));
    }

    [Fact]
    public void ExpiredToken_FailsValidation()
    {
        var now = DateTime.UtcNow;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key));
        var token = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: new[] { new Claim(ClaimTypes.Email, "user@example.com") },
            notBefore: now.AddMinutes(-10),
            expires: now.AddMinutes(-5),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)));

        var parameters = CreateParameters(Key);
        parameters.ClockSkew = TimeSpan.Zero;

        Assert.ThrowsAny<Exception>(() =>
            new JwtSecurityTokenHandler().ValidateToken(token, parameters, out _));
    }

    [Fact]
    public void MalformedToken_FailsValidation()
    {
        Assert.ThrowsAny<Exception>(() =>
            new JwtSecurityTokenHandler().ValidateToken(
                "not-a-jwt",
                CreateParameters(Key),
                out _));
    }

    private static UserEntity User() => new()
    {
        Id = Guid.NewGuid(),
        Email = "user@example.com",
        Name = "User",
        PasswordHash = "hash",
        IsActive = true,
        CreatedAt = DateTime.UtcNow
    };

    private static JwtService CreateJwt()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = Key,
                ["Jwt:Issuer"] = Issuer,
                ["Jwt:Audience"] = Audience,
                ["Jwt:DurationInMinutes"] = "60"
            })
            .Build();
        return new JwtService(configuration);
    }

    private static TokenValidationParameters CreateParameters(string key) => new()
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
        ValidateIssuer = true,
        ValidIssuer = Issuer,
        ValidateAudience = true,
        ValidAudience = Audience,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30)
    };

    private static ClaimsPrincipal Validate(string token, TimeSpan clockSkew)
    {
        var parameters = CreateParameters(Key);
        parameters.ClockSkew = clockSkew;
        return new JwtSecurityTokenHandler().ValidateToken(token, parameters, out _);
    }
}

internal static class ClockSkew
{
    public static TimeSpan Zero() => TimeSpan.Zero;
}
