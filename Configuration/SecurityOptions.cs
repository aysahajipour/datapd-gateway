namespace DataPdAI.Gateway.Configuration;

public sealed class SecurityOptions
{
    public const string SectionName = "Security";

    public const string AdminRole = "Admin";

    /// <summary>
    /// Bootstrap/system account created by the existing seeder.
    /// This is the only built-in administrative principal when AdminEmails is empty.
    /// </summary>
    public const string SystemAdminEmail = "system@gateway.local";

    public const int MinimumJwtKeyBytes = 32;

    /// <summary>
    /// Emails that receive the Admin role claim in issued JWTs.
    /// Empty falls back to <see cref="SystemAdminEmail"/> only.
    /// </summary>
    public List<string> AdminEmails { get; set; } = new();
}
