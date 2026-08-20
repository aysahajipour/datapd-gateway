namespace DataPdAI.Gateway.Configuration;

public sealed class SecurityOptions
{
    public const string SectionName = "Security";

    public const string AdminRole = "Admin";

    /// <summary>
    /// Emails that receive the Admin role claim in issued JWTs.
    /// Empty means no user is treated as admin.
    /// </summary>
    public List<string> AdminEmails { get; set; } = new();
}
