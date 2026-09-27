namespace DataPdAI.Gateway.Interfaces;

public interface IOtpService
{
    /// <summary>
    /// Generates a cryptographic numeric OTP, stores only its hash, and delivers it over SMS.
    /// </summary>
    Task SendAsync(
        string purpose,
        string destination,
        Guid? userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Consumes the newest open challenge for the destination + purpose. Single-use.
    /// </summary>
    Task VerifyAsync(
        string purpose,
        string destination,
        string code,
        CancellationToken cancellationToken = default);
}
