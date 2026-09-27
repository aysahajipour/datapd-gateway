using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Services;

public sealed class TokenRevocationService : ITokenRevocationService
{
    private readonly GatewayDbContext _db;

    public TokenRevocationService(GatewayDbContext db)
    {
        _db = db;
    }

    public async Task RevokeAsync(
        string jti,
        Guid? userId,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(jti))
            return;

        var key = jti.Trim();
        var existing = await _db.RevokedTokens
            .FirstOrDefaultAsync(x => x.Jti == key, cancellationToken);

        if (existing is not null)
            return;

        _db.RevokedTokens.Add(new RevokedTokenEntity
        {
            Jti = key,
            UserId = userId,
            RevokedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = expiresAtUtc.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(expiresAtUtc, DateTimeKind.Utc)
                : expiresAtUtc.ToUniversalTime()
        });

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Concurrent logout / unique race — treat as already revoked.
            _db.ChangeTracker.Clear();
        }
    }

    public Task<bool> IsRevokedAsync(
        string jti,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(jti))
            return Task.FromResult(false);

        var key = jti.Trim();
        var now = DateTime.UtcNow;
        return _db.RevokedTokens.AnyAsync(
            x => x.Jti == key && x.ExpiresAtUtc >= now,
            cancellationToken);
    }
}
