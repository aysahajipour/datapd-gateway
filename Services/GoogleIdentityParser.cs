using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using DataPdAI.Gateway.Interfaces;

namespace DataPdAI.Gateway.Services;

public static class GoogleIdentityParser
{
    public const string GenericFailure = "Google authentication failed.";

    public static bool TryCreate(
        ClaimsPrincipal? principal,
        out GoogleIdentity? identity)
    {
        identity = null;

        if (principal is null)
            return false;

        var subject = FirstClaim(
            principal,
            "sub",
            JwtRegisteredClaimNames.Sub,
            ClaimTypes.NameIdentifier);

        var email = FirstClaim(
            principal,
            "email",
            JwtRegisteredClaimNames.Email,
            ClaimTypes.Email);

        if (string.IsNullOrWhiteSpace(subject) ||
            string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        subject = subject.Trim();
        email = email.Trim().ToLowerInvariant();

        if (subject.Length > 255 || email.Length > 200)
            return false;

        if (!email.Contains('@', StringComparison.Ordinal))
            return false;

        var name = FirstClaim(
            principal,
            "name",
            ClaimTypes.Name);

        identity = new GoogleIdentity
        {
            Subject = subject,
            Email = email,
            EmailVerified = IsVerified(principal),
            Name = string.IsNullOrWhiteSpace(name)
                ? null
                : name.Trim()
        };

        return true;
    }

    public static string ResolveDisplayName(
        string? googleName,
        string email)
    {
        if (!string.IsNullOrWhiteSpace(googleName))
            return Truncate(googleName.Trim(), 100);

        var at = email.IndexOf('@');

        if (at > 0)
        {
            var local = email[..at];

            if (local.Length > 0 &&
                local.All(IsSafeNameChar))
            {
                return Truncate(local, 100);
            }
        }

        return "Google User";
    }

    private static bool IsVerified(
        ClaimsPrincipal principal)
    {
        var raw = FirstClaim(
            principal,
            "email_verified",
            "verified_email");

        return string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(raw, "True", StringComparison.Ordinal) ||
               string.Equals(raw, "1", StringComparison.OrdinalIgnoreCase);
    }

    private static string? FirstClaim(
        ClaimsPrincipal principal,
        params string[] types)
    {
        foreach (var type in types)
        {
            var value = principal.FindFirst(type)?.Value;

            if (!string.IsNullOrWhiteSpace(value))
                return value;
        }

        return null;
    }

    private static bool IsSafeNameChar(char c) =>
        char.IsLetterOrDigit(c) ||
        c is '.' or '_' or '+' or '-';

    private static string Truncate(
        string value,
        int maxLength) =>
        value.Length <= maxLength
            ? value
            : value[..maxLength];
}
