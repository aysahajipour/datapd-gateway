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
        var key = _configuration["Jwt:Key"];

        if (string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException("JWT key is not configured.");

        var securityKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(key));

        var credentials = new SigningCredentials(
            securityKey,
            SecurityAlgorithms.HmacSha256);

        var displayName = SignInIdentifier(user);

        var claims = new List<Claim>
        {
            new(
                ClaimTypes.NameIdentifier,
                user.Id.ToString()),

            new(
                ClaimTypes.Name,
                displayName),

            new(
                JwtRegisteredClaimNames.Jti,
                Guid.NewGuid().ToString("N"))
        };

        if (!string.IsNullOrWhiteSpace(user.Email))
        {
            claims.Add(new Claim(
                ClaimTypes.Email,
                user.Email));
        }

        if (!string.IsNullOrWhiteSpace(user.NormalizedPhone))
        {
            claims.Add(new Claim(
                "phone_number",
                user.NormalizedPhone));

            claims.Add(new Claim(
                "phone_number_verified",
                user.PhoneVerified ? "true" : "false"));
        }

        if (IsAdminUser(user))
        {
            claims.Add(new Claim(
                ClaimTypes.Role,
                SecurityOptions.AdminRole));
        }

        var durationMinutes =
            _configuration.GetValue("Jwt:DurationInMinutes", 10080);

        if (durationMinutes <= 0)
            durationMinutes = 10080;

        var issuer = _configuration["Jwt:Issuer"];
        var audience = _configuration["Jwt:Audience"];
        if (string.IsNullOrWhiteSpace(issuer))
            issuer = "DataPdAI.Gateway";
        if (string.IsNullOrWhiteSpace(audience))
            audience = "DataPdAI.Gateway";

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: DateTime.UtcNow.AddSeconds(-1),
            expires: DateTime.UtcNow.AddMinutes(durationMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler()
            .WriteToken(token);
    }

    /// <summary>
    /// The identifier carried in the Name claim. Phone-first accounts have no email, so it
    /// falls back to the phone.
    /// </summary>
    public static string SignInIdentifier(UserEntity user) =>
        user.Email
        ?? user.NormalizedPhone
        ?? user.Id.ToString();

    public bool IsAdminEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return false;

        var trimmed = email.Trim();

        if (string.Equals(
                trimmed,
                SecurityOptions.SystemAdminEmail,
                StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var admins = _configuration
            .GetSection($"{SecurityOptions.SectionName}:AdminEmails")
            .Get<string[]>()
            ?? Array.Empty<string>();

        return admins.Any(a =>
            string.Equals(
                a?.Trim(),
                trimmed,
                StringComparison.OrdinalIgnoreCase));
    }

    public bool IsAdminUser(UserEntity user) => user.IsAdmin || IsAdminEmail(user.Email) ||
        (_configuration.GetSection("Security:AdminUserIds").Get<string[]>() ?? Array.Empty<string>())
        .Any(id => Guid.TryParse(id, out var parsed) && parsed == user.Id);

    public bool IsBootstrapAdminUser(UserEntity user) => IsAdminEmail(user.Email) ||
        (_configuration.GetSection("Security:AdminUserIds").Get<string[]>() ?? Array.Empty<string>())
        .Any(id => Guid.TryParse(id, out var parsed) && parsed == user.Id);
}
