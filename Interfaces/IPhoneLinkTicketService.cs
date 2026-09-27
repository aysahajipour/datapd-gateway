using DataPdAI.Gateway.Persistence.Entities;

namespace DataPdAI.Gateway.Interfaces;

public interface IPhoneLinkTicketService
{
    /// <summary>
    /// Persists a single-use ticket for <paramref name="userId"/> and returns the plaintext token.
    /// The plaintext is never stored — only its SHA-256 hash.
    /// </summary>
    Task<string> IssueAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolves an unconsumed, unexpired ticket without consuming it.
    /// </summary>
    Task<PhoneLinkTicketEntity?> ResolveAsync(
        string linkToken,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks the ticket consumed. Call only after the OTP verification succeeded.
    /// </summary>
    Task ConsumeAsync(
        PhoneLinkTicketEntity ticket,
        CancellationToken cancellationToken = default);
}
