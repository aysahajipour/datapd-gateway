namespace DataPdAI.Gateway.Services.Sms;

public interface ISmsSender
{
    /// <summary>
    /// Sends an OTP via the configured SMS provider.
    /// <paramref name="otpCode"/> is required for SMS.ir verify templates and must never be logged.
    /// </summary>
    Task SendOtpAsync(
        string phoneNumber,
        string otpCode,
        CancellationToken cancellationToken = default);
}
