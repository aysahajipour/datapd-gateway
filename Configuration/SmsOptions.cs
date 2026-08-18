namespace DataPdAI.Gateway.Configuration;

public sealed class SmsOptions
{
    public const string SectionName = "Sms";

    public bool Enabled { get; set; }

    public string Provider { get; set; } = "SmsIr";

    public string BaseUrl { get; set; } = "https://api.sms.ir";

    public string ApiKey { get; set; } = string.Empty;

    public string OtpTemplateId { get; set; } = string.Empty;

    public int OtpExpirationMinutes { get; set; } = 2;

    public int ResendCooldownSeconds { get; set; } = 60;

    public int MaxAttempts { get; set; } = 5;

    public int DailyLimitPerPhone { get; set; } = 10;
}
