namespace DataPdAI.Gateway.Interfaces;

public interface ITokenRevocationService
{
    Task RevokeAsync(
        string jti,
        Guid? userId,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default);

    Task<bool> IsRevokedAsync(
        string jti,
        CancellationToken cancellationToken = default);
}
