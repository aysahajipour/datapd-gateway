namespace DataPdAI.Gateway.Configuration;

public static class SecurityOptions
{
    public const string AdminRole = "Admin";

    // Bootstrap/system account created by the existing seeder.
    // This is the only built-in administrative principal.
    public const string SystemAdminEmail = "system@gateway.local";

    public const int MinimumJwtKeyBytes = 32;
}
