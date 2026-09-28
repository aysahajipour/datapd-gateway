namespace DataPdAI.Gateway.Interfaces;

/// <summary>
/// Absolute UTC deadlines for a dispatched (or deliberately silent) OTP. Clients derive
/// countdowns from these instead of ticking a local counter.
/// </summary>
public sealed record OtpDispatch(DateTime ExpiresAtUtc, DateTime ResendAvailableAtUtc);

public interface IOtpService
{
    /// <summary>
    /// Generates a cryptographic numeric OTP, stores only its hash, and delivers it over SMS.
    /// </summary>
    Task<OtpDispatch> SendAsync(
        string purpose,
        string destination,
        Guid? userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deadlines a fresh send would produce now. Used by anti-enumeration paths that
    /// answer "sent" without dispatching, so their response shape matches a real send.
    /// </summary>
    OtpDispatch EstimateDispatch();

    /// <summary>
    /// Consumes the newest open challenge for the destination + purpose. Single-use.
    /// Throws <see cref="Exceptions.OtpInvalidException"/> for wrong, expired, or used codes.
    /// </summary>
    Task VerifyAsync(
        string purpose,
        string destination,
        string code,
        CancellationToken cancellationToken = default);
}
