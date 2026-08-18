using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;

public sealed class OtpService : IOtpService
{
    public const string GenericRequestMessage =
        "If the phone number is registered, an OTP has been sent.";

    private const string GenericVerifyError = "Invalid or expired code.";

    private readonly GatewayDbContext _db;
    private readonly IOtpDeliveryService _delivery;
    private readonly JwtService _jwt;
    private readonly OtpOptions _options;
    private readonly ILogger<OtpService> _logger;

    public OtpService(
        GatewayDbContext db,
        IOtpDeliveryService delivery,
        JwtService jwt,
        IOptions<OtpOptions> options,
        ILogger<OtpService> logger)
    {
        _db = db;
        _delivery = delivery;
        _jwt = jwt;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<OtpRequestResult> RequestAsync(
        string phoneNumber,
        CancellationToken cancellationToken = default)
    {
        if (!PhoneNormalizer.TryNormalize(phoneNumber, out var phone))
            return OtpRequestResult.Fail("Invalid phone number.", 400);

        var now = DateTime.UtcNow;
        var dayStart = now.Date;

        var dailyCount = await _db.OtpCodes
            .CountAsync(x => x.PhoneNumber == phone && x.CreatedAt >= dayStart, cancellationToken);

        if (dailyCount >= _options.DailyLimitPerPhone)
        {
            _logger.LogWarning(
                "OTP daily limit reached destinationMasked={DestinationMasked}",
                PhoneNormalizer.Mask(phone));
            return OtpRequestResult.Fail("Too many OTP requests. Try again later.", 429);
        }

        var latest = await _db.OtpCodes
            .Where(x => x.PhoneNumber == phone)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (latest is not null)
        {
            var cooldown = TimeSpan.FromSeconds(Math.Max(0, _options.ResendCooldownSeconds));
            var remaining = latest.CreatedAt.Add(cooldown) - now;
            if (remaining > TimeSpan.Zero)
                return OtpRequestResult.Fail("Please wait before requesting another code.", 429);
        }

        var user = await _db.Users
            .FirstOrDefaultAsync(x => x.PhoneNumber == phone && x.IsActive, cancellationToken);

        var code = OtpGenerator.CreateNumericCode(_options.Length);
        var requestId = Guid.NewGuid();
        var challenge = new OtpCodeEntity
        {
            Id = Guid.NewGuid(),
            UserId = user?.Id,
            PhoneNumber = phone,
            CodeHash = ApiKeyHasher.ComputeHash(code),
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(Math.Max(1, _options.ExpirationMinutes)),
            Attempts = 0,
            MaxAttempts = Math.Max(1, _options.MaxAttempts),
            RequestId = requestId
        };

        _db.OtpCodes.Add(challenge);
        await _db.SaveChangesAsync(cancellationToken);

        try
        {
            await _delivery.SendAsync(phone, code, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _db.OtpCodes.Remove(challenge);
            await _db.SaveChangesAsync(CancellationToken.None);
            throw;
        }
        catch (Exception ex)
        {
            _db.OtpCodes.Remove(challenge);
            await _db.SaveChangesAsync(cancellationToken);
            _logger.LogError(
                ex,
                "OTP delivery failed requestId={RequestId} destinationMasked={DestinationMasked}",
                requestId,
                PhoneNormalizer.Mask(phone));
            return OtpRequestResult.Fail("Unable to send verification code. Please try again later.", 503);
        }

        _logger.LogInformation(
            "OTP requested requestId={RequestId} destinationMasked={DestinationMasked}",
            requestId,
            PhoneNormalizer.Mask(phone));

        return OtpRequestResult.Ok(GenericRequestMessage);
    }

    public async Task<OtpVerifyResult> VerifyAsync(
        string phoneNumber,
        string code,
        CancellationToken cancellationToken = default)
    {
        if (!PhoneNormalizer.TryNormalize(phoneNumber, out var phone))
            return OtpVerifyResult.Fail("Invalid phone number.", 400);

        if (string.IsNullOrWhiteSpace(code))
            return OtpVerifyResult.Fail(GenericVerifyError, 400);

        var supplied = code.Trim();
        var challenge = await _db.OtpCodes
            .Where(x => x.PhoneNumber == phone && x.UsedAt == null)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (challenge is null)
            return OtpVerifyResult.Fail(GenericVerifyError, 401);

        if (challenge.ExpiresAt <= DateTime.UtcNow)
            return OtpVerifyResult.Fail(GenericVerifyError, 401);

        if (challenge.Attempts >= challenge.MaxAttempts)
            return OtpVerifyResult.Fail("Too many attempts. Request a new code.", 429);

        challenge.Attempts++;

        var suppliedHash = ApiKeyHasher.ComputeHash(supplied);
        if (!OtpGenerator.FixedTimeEquals(suppliedHash, challenge.CodeHash))
        {
            await _db.SaveChangesAsync(cancellationToken);
            return OtpVerifyResult.Fail(GenericVerifyError, 401);
        }

        challenge.UsedAt = DateTime.UtcNow;

        var user = await _db.Users
            .FirstOrDefaultAsync(x => x.PhoneNumber == phone && x.IsActive, cancellationToken);

        if (user is null)
        {
            await _db.SaveChangesAsync(cancellationToken);
            _logger.LogInformation(
                "OTP verified without matching user requestId={RequestId} destinationMasked={DestinationMasked}",
                challenge.RequestId,
                PhoneNormalizer.Mask(phone));
            return OtpVerifyResult.Fail(GenericVerifyError, 401);
        }

        user.PhoneVerified = true;
        user.LastLogin = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "OTP login succeeded requestId={RequestId} destinationMasked={DestinationMasked}",
            challenge.RequestId,
            PhoneNormalizer.Mask(phone));

        return OtpVerifyResult.Ok(_jwt.GenerateToken(user));
    }
}
