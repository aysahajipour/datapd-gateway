namespace DataPdAI.Gateway.Services.Sms;

/// <summary>
/// Production-safe sender used when Sms:Enabled is false.
/// Calls no provider. SmsIrSender is registered only when Enabled=true.
/// </summary>
public sealed class DisabledSmsSender : ISmsSender
{
    public const string DisabledMessage = "SMS delivery is currently disabled.";

    public Task SendOtpAsync(
        string phoneNumber,
        string otpCode,
        CancellationToken cancellationToken = default)
    {
        throw new SmsDeliveryException(DisabledMessage);
    }
}
