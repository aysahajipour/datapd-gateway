using System.Security.Cryptography;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;

public sealed class PhoneLinkTicketService : IPhoneLinkTicketService
{
    private const int TokenBytes = 32;

    private readonly GatewayDbContext _db;
    private readonly OtpOptions _options;

    public PhoneLinkTicketService(
        GatewayDbContext db,
        IOptions<OtpOptions> options)
    {
        _db = db;
        _options = options.Value;
    }

    public async Task<string> IssueAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        // A pending link means the previous ticket is stale — retire it so only one is live.
        var pending = await _db.PhoneLinkTickets
            .Where(x => x.UserId == userId && x.ConsumedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var stale in pending)
            stale.ConsumedAt = DateTime.UtcNow;

        var token = Base64Url(RandomNumberGenerator.GetBytes(TokenBytes));
        var minutes = _options.LinkTicketMinutes <= 0 ? 15 : _options.LinkTicketMinutes;

        _db.PhoneLinkTickets.Add(new PhoneLinkTicketEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TokenHash = OtpHashing.Sha256Hex(token),
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddMinutes(minutes)
        });

        await _db.SaveChangesAsync(cancellationToken);
        return token;
    }

    public async Task<PhoneLinkTicketEntity?> ResolveAsync(
        string linkToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(linkToken))
            return null;

        var hash = OtpHashing.Sha256Hex(linkToken.Trim());

        var ticket = await _db.PhoneLinkTickets
            .FirstOrDefaultAsync(x => x.TokenHash == hash, cancellationToken);

        if (ticket is null ||
            ticket.ConsumedAt is not null ||
            ticket.ExpiresAt <= DateTime.UtcNow)
        {
            return null;
        }

        return ticket;
    }

    public async Task ConsumeAsync(
        PhoneLinkTicketEntity ticket,
        CancellationToken cancellationToken = default)
    {
        ticket.ConsumedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
