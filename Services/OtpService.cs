using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Exceptions;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Security;
using DataPdAI.Gateway.Services.Sms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;

public sealed class OtpService : IOtpService
{
    private readonly GatewayDbContext _db;
    private readonly OtpOptions _options;
    private readonly SmsOptions _smsOptions;
    private readonly ISmsSender _sms;
    private readonly ILogger<OtpService> _logger;

    public OtpService(
        GatewayDbContext db,
        IOptions<OtpOptions> options,
        ISmsSender sms,
        IOptions<SmsOptions> smsOptions,
        ILogger<OtpService> logger)
    {
        _db = db;
        _options = options.Value;
        _smsOptions = smsOptions.Value;
        _sms = sms;
        _logger = logger;
    }

    public OtpDispatch EstimateDispatch()
    {
        var now = DateTime.UtcNow;
        return new OtpDispatch(
            now.AddMinutes(_options.ExpirationMinutes),
            now.AddSeconds(_options.ResendCooldownSeconds));
    }

    public async Task<OtpDispatch> SendAsync(
        string purpose,
        string destination,
        Guid? userId,
        CancellationToken cancellationToken = default)
    {
        EnsureEnabled();
        EnsureSmsEnabled();

        var normalizedPurpose = OtpPurposes.Normalize(purpose)
            ?? throw new InvalidAuthRequestException("Invalid OTP purpose.");

        if (!SmsIrMobileNormalizer.TryNormalize(destination, out var normalized))
            throw new InvalidAuthRequestException("Invalid mobile number format.");

        var hourAgo = DateTime.UtcNow.AddHours(-1);
        var sendsLastHour = await _db.OtpChallenges
            .Where(x =>
                x.Destination == normalized &&
                x.Purpose == normalizedPurpose &&
                x.CreatedAt >= hourAgo)
            .Select(x => x.CreatedAt)
            .ToListAsync(cancellationToken);

        if (sendsLastHour.Count >= _options.MaxSendsPerHour)
        {
            var windowFreesAt = sendsLastHour.Min().AddHours(1);
            throw new OtpRateLimitedException(
                "Too many verification codes requested. Try again later.",
                SecondsUntil(windowFreesAt));
        }

        var recent = await _db.OtpChallenges
            .Where(x =>
                x.Destination == normalized &&
                x.Purpose == normalizedPurpose &&
                x.ConsumedAt == null)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (recent?.LastSentAt is DateTime lastSent)
        {
            var cooldown = TimeSpan.FromSeconds(_options.ResendCooldownSeconds);
            var remaining = lastSent.Add(cooldown) - DateTime.UtcNow;
            if (remaining > TimeSpan.Zero)
            {
                var retryAfter = (int)Math.Ceiling(remaining.TotalSeconds);
                throw new OtpRateLimitedException(
                    $"Please wait {retryAfter} seconds before requesting another code.",
                    retryAfter);
            }
        }

        // Invalidate prior open challenges for the same destination + purpose.
        var open = await _db.OtpChallenges
            .Where(x =>
                x.Destination == normalized &&
                x.Purpose == normalizedPurpose &&
                x.ConsumedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var prior in open)
            prior.ConsumedAt = DateTime.UtcNow;

        var code = OtpHashing.CreateNumericOtp(_options.Length);
        var sentAt = DateTime.UtcNow;
        var challenge = new OtpChallengeEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Purpose = normalizedPurpose,
            Destination = normalized,
            CodeHash = OtpHashing.Sha256Hex(code),
            AttemptCount = 0,
            CreatedAt = sentAt,
            ExpiresAt = sentAt.AddMinutes(_options.ExpirationMinutes),
            LastSentAt = sentAt
        };

        _db.OtpChallenges.Add(challenge);
        await _db.SaveChangesAsync(cancellationToken);

        try
        {
            await _sms.SendOtpAsync(normalized, code, cancellationToken);
        }
        catch (SmsDeliveryException ex)
        {
            _logger.LogWarning(
                "OTP SMS delivery failed purpose={Purpose} destinationMasked={Masked}",
                normalizedPurpose,
                SmsIrMobileNormalizer.Mask(normalized));

            challenge.ConsumedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);

            throw new SmsUnavailableException(ex.Message);
        }

        _logger.LogInformation(
            "OTP sent purpose={Purpose} destinationMasked={Masked} userId={UserId}",
            normalizedPurpose,
            SmsIrMobileNormalizer.Mask(normalized),
            userId);

        return new OtpDispatch(
            challenge.ExpiresAt,
            sentAt.AddSeconds(_options.ResendCooldownSeconds));
    }

    public async Task VerifyAsync(
        string purpose,
        string destination,
        string code,
        CancellationToken cancellationToken = default)
    {
        EnsureEnabled();

        var normalizedPurpose = OtpPurposes.Normalize(purpose)
            ?? throw new InvalidAuthRequestException("Invalid OTP purpose.");

        if (!SmsIrMobileNormalizer.TryNormalize(destination, out var normalized))
            throw new OtpInvalidException();

        if (string.IsNullOrWhiteSpace(code))
            throw new OtpInvalidException();

        var challenge = await _db.OtpChallenges
            .Where(x =>
                x.Destination == normalized &&
                x.Purpose == normalizedPurpose &&
                x.ConsumedAt == null)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (challenge is null || challenge.ExpiresAt <= DateTime.UtcNow)
            throw new OtpInvalidException();

        if (challenge.AttemptCount >= _options.MaxAttempts)
        {
            throw new OtpRateLimitedException(
                "Too many attempts. Request a new code.",
                code: AuthErrorCodes.OtpAttemptsExceeded);
        }

        challenge.AttemptCount++;

        var hash = OtpHashing.Sha256Hex(code.Trim());
        if (!OtpHashing.FixedTimeEqualsHex(hash, challenge.CodeHash))
        {
            await _db.SaveChangesAsync(cancellationToken);
            throw new OtpInvalidException();
        }

        challenge.ConsumedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    private static int SecondsUntil(DateTime utc) =>
        Math.Max(1, (int)Math.Ceiling((utc - DateTime.UtcNow).TotalSeconds));

    private void EnsureEnabled()
    {
        if (!_options.Enabled)
            throw new OtpUnavailableException();
    }

    private void EnsureSmsEnabled()
    {
        if (!_smsOptions.Enabled)
            throw new SmsUnavailableException(DisabledSmsSender.DisabledMessage);
    }
}
