namespace DataPdAI.Gateway.Services;

/// <summary>
/// Server-side hosted-domain allowlist check using verified token claims only.
/// </summary>
public static class GoogleHostedDomainPolicy
{
    public static bool IsAllowed(
        string email,
        string? hostedDomainFromToken,
        IEnumerable<string> allowedHostedDomains)
    {
        var allowed = allowedHostedDomains
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Select(d => d.Trim().ToLowerInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (allowed.Count == 0)
            return true;

        var domain = hostedDomainFromToken;

        if (string.IsNullOrWhiteSpace(domain))
        {
            var at = email.LastIndexOf('@');
            if (at > 0 && at < email.Length - 1)
                domain = email[(at + 1)..].ToLowerInvariant();
        }
        else
        {
            domain = domain.Trim().ToLowerInvariant();
        }

        return !string.IsNullOrWhiteSpace(domain) &&
               allowed.Contains(domain, StringComparer.OrdinalIgnoreCase);
    }
}
