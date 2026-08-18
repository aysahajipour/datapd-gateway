using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.IdentityModel.Tokens;

namespace DataPdAI.Gateway.Services;

public sealed class JwtService
{
    private readonly IConfiguration _configuration;

    public JwtService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public string GenerateToken(UserEntity user)
    {
        var key = JwtKeyValidator.Validate(
            _configuration["Jwt:Key"],
            isDevelopment: true);

        var securityKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(key));

        var credentials = new SigningCredentials(
            securityKey,
            SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(
                ClaimTypes.NameIdentifier,
                user.Id.ToString()),

            new Claim(
                ClaimTypes.Name,
                user.Email),

            new Claim(
                ClaimTypes.Email,
                user.Email)
        }
        .Concat(string.Equals(
                user.Email,
                SecurityOptions.SystemAdminEmail,
                StringComparison.OrdinalIgnoreCase)
            ? new[]
            {
                new Claim(
                    ClaimTypes.Role,
                    SecurityOptions.AdminRole)
            }
            : Array.Empty<Claim>())
        .ToArray();

        var durationMinutes =
            _configuration.GetValue(
                "Jwt:DurationInMinutes",
                15);

        if (durationMinutes <= 0)
            durationMinutes = 15;

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddMinutes(durationMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler()
            .WriteToken(token);
    }
}
