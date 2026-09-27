namespace DataPdAI.Gateway.Configuration;

/// <summary>
/// Phone OTP configuration. Default Enabled=false keeps existing password auth unchanged.
/// </summary>
public sealed class OtpOptions
{
    public const string SectionName = "Otp";

    public bool Enabled { get; set; }

    public int Length { get; set; } = 6;

    public int ExpirationMinutes { get; set; } = 2;

    public int MaxAttempts { get; set; } = 5;

    public int ResendCooldownSeconds { get; set; } = 120;

    public int MaxSendsPerHour { get; set; } = 5;

    /// <summary>
    /// Lifetime of the Google phone-link ticket handed to the browser instead of an access JWT.
    /// </summary>
    public int LinkTicketMinutes { get; set; } = 15;
}
