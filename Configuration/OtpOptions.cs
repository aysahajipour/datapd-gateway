namespace DataPdAI.Gateway.Configuration;

public sealed class OtpOptions
{
    public const string SectionName = "Otp";

    public int Length { get; set; } = 6;

    public int ExpirationMinutes { get; set; } = 2;

    public int ResendCooldownSeconds { get; set; } = 60;

    public int MaxAttempts { get; set; } = 5;

    public int DailyLimitPerPhone { get; set; } = 10;

    public string DeliveryProvider { get; set; } = "Development";
}
