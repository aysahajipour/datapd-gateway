namespace DataPdAI.Gateway.Services.Sms;

/// <summary>
/// Test-only SMS sender. Never register as the production ISmsSender.
/// </summary>
public sealed class MockSmsSender : ISmsSender
{
    public List<(string Phone, string Code)> Sent { get; } = new();

    public Task SendOtpAsync(
        string phoneNumber,
        string otpCode,
        CancellationToken cancellationToken = default)
    {
        Sent.Add((phoneNumber, otpCode));
        return Task.CompletedTask;
    }
}
