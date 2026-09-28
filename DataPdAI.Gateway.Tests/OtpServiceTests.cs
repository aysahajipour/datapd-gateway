using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Exceptions;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Security;
using DataPdAI.Gateway.Services;
using DataPdAI.Gateway.Services.Sms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Tests;

public sealed class OtpServiceTests
{
    private const string TestPhoneInput = "09121234567";
    private const string TestPhoneNormalized = "9121234567";
    private const string TestOtp = "123456";
    private const string Purpose = OtpPurposes.Registration;

    [Fact]
    public void SmsIrMobileNormalizer_NormalizesIranianFormats()
    {
        Assert.True(SmsIrMobileNormalizer.TryNormalize("09121234567", out var a));
        Assert.True(SmsIrMobileNormalizer.TryNormalize("+989121234567", out var b));
        Assert.True(SmsIrMobileNormalizer.TryNormalize("989121234567", out var c));
        Assert.Equal(TestPhoneNormalized, a);
        Assert.Equal(a, b);
        Assert.Equal(a, c);
        Assert.Equal("******4567", SmsIrMobileNormalizer.Mask(a));
        Assert.False(SmsIrMobileNormalizer.TryNormalize("12345", out _));
    }

    [Fact]
    public void OtpHashing_CreatesRequestedLength()
    {
        var code = OtpHashing.CreateNumericOtp(6);
        Assert.Equal(6, code.Length);
        Assert.True(code.All(char.IsDigit));
    }

    [Fact]
    public async Task Send_StoresHashOnly_AndDeliversSixDigitCode()
    {
        var (service, db, sms, logger) = Create();

        await service.SendAsync(Purpose, TestPhoneInput, userId: null);

        Assert.Equal(1, sms.SendCount);
        Assert.Equal(TestPhoneNormalized, sms.LastPhone);
        Assert.Equal(6, sms.LastCode!.Length);
        Assert.True(sms.LastCode.All(char.IsDigit));

        var stored = Assert.Single(db.OtpChallenges);
        Assert.Equal(Purpose, stored.Purpose);
        Assert.Equal(TestPhoneNormalized, stored.Destination);
        Assert.Equal(OtpHashing.Sha256Hex(sms.LastCode), stored.CodeHash);
        Assert.NotEqual(sms.LastCode, stored.CodeHash);
        Assert.Null(stored.ConsumedAt);
        Assert.DoesNotContain(logger.Messages, m => m.Contains(sms.LastCode, StringComparison.Ordinal));
        Assert.DoesNotContain(logger.Messages, m => m.Contains(TestPhoneInput, StringComparison.Ordinal));
        Assert.DoesNotContain(logger.Messages, m => m.Contains(TestPhoneNormalized, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Verify_ExpiredChallenge_IsRejected()
    {
        var (service, db, _, _) = Create();
        db.OtpChallenges.Add(CreateChallenge(expiresAt: DateTime.UtcNow.AddMinutes(-1)));
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<OtpInvalidException>(
            () => service.VerifyAsync(Purpose, TestPhoneInput, TestOtp));
    }

    [Fact]
    public async Task Verify_WrongCode_IncrementsAttempts_ThenBlocks()
    {
        var (service, db, _, _) = Create(maxAttempts: 2);
        db.OtpChallenges.Add(CreateChallenge());
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<OtpInvalidException>(
            () => service.VerifyAsync(Purpose, TestPhoneInput, "000000"));
        await Assert.ThrowsAsync<OtpInvalidException>(
            () => service.VerifyAsync(Purpose, TestPhoneInput, "000000"));

        var blocked = await Assert.ThrowsAsync<OtpRateLimitedException>(
            () => service.VerifyAsync(Purpose, TestPhoneInput, TestOtp));
        Assert.Equal(429, blocked.StatusCode);

        var stored = Assert.Single(db.OtpChallenges.AsNoTracking());
        Assert.Equal(2, stored.AttemptCount);
        Assert.Null(stored.ConsumedAt);
    }

    [Fact]
    public async Task Verify_Success_ConsumesChallenge_AndRejectsReuse()
    {
        var (service, db, _, _) = Create();
        var userId = Guid.NewGuid();
        db.OtpChallenges.Add(CreateChallenge(userId: userId));
        await db.SaveChangesAsync();

        await service.VerifyAsync(Purpose, TestPhoneInput, TestOtp);

        var stored = Assert.Single(db.OtpChallenges.AsNoTracking());
        Assert.NotNull(stored.ConsumedAt);
        Assert.Equal(userId, stored.UserId);

        await Assert.ThrowsAsync<OtpInvalidException>(
            () => service.VerifyAsync(Purpose, TestPhoneInput, TestOtp));
    }

    [Fact]
    public async Task Send_EnforcesResendCooldown()
    {
        var (service, db, sms, _) = Create(cooldownSeconds: 60);

        await service.SendAsync(Purpose, TestPhoneInput, userId: null);
        var second = await Assert.ThrowsAsync<OtpRateLimitedException>(
            () => service.SendAsync(Purpose, TestPhoneInput, userId: null));

        Assert.Equal(429, second.StatusCode);
        Assert.Equal(1, sms.SendCount);
        Assert.Equal(1, db.OtpChallenges.Count(x => x.ConsumedAt == null));
    }

    [Fact]
    public async Task Send_EnforcesHourlyLimit()
    {
        var (service, db, _, _) = Create(maxSendsPerHour: 2);

        db.OtpChallenges.Add(CreateChallenge(createdAt: DateTime.UtcNow.AddMinutes(-10), code: "111111"));
        db.OtpChallenges.Add(CreateChallenge(createdAt: DateTime.UtcNow.AddMinutes(-5), code: "222222"));
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<OtpRateLimitedException>(
            () => service.SendAsync(Purpose, TestPhoneInput, userId: null));

        Assert.Equal(429, ex.StatusCode);
    }

    [Fact]
    public async Task Send_DeliveryFailure_ConsumesChallenge()
    {
        var (service, db, sms, _) = Create();
        sms.Throw = new SmsDeliveryException("delivery failed");

        var ex = await Assert.ThrowsAsync<SmsUnavailableException>(
            () => service.SendAsync(Purpose, TestPhoneInput, userId: null));

        Assert.Equal(503, ex.StatusCode);
        var stored = Assert.Single(db.OtpChallenges);
        Assert.NotNull(stored.ConsumedAt);
    }

    [Fact]
    public async Task Send_PropagatesCancellation()
    {
        var (service, _, sms, _) = Create();
        sms.Delay = Timeout.InfiniteTimeSpan;
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.SendAsync(Purpose, TestPhoneInput, userId: null, cts.Token));
    }

    [Fact]
    public async Task Send_InvalidPurpose_Throws()
    {
        var (service, _, _, _) = Create();

        await Assert.ThrowsAsync<InvalidAuthRequestException>(
            () => service.SendAsync("not-a-purpose", TestPhoneInput, userId: null));
    }

    [Fact]
    public async Task Send_WhenOtpDisabled_Throws()
    {
        var (service, _, _, _) = Create(otpEnabled: false);

        await Assert.ThrowsAsync<OtpUnavailableException>(
            () => service.SendAsync(Purpose, TestPhoneInput, userId: null));
    }

    [Fact]
    public async Task Send_WhenSmsDisabled_Throws()
    {
        var (service, _, sms, _) = Create(smsEnabled: false);

        await Assert.ThrowsAsync<SmsUnavailableException>(
            () => service.SendAsync(Purpose, TestPhoneInput, userId: null));

        Assert.Equal(0, sms.SendCount);
    }

    [Fact]
    public async Task Send_InvalidatesPriorOpenChallenges()
    {
        var (service, db, _, _) = Create(cooldownSeconds: 0);

        await service.SendAsync(Purpose, TestPhoneInput, userId: null);
        await service.SendAsync(Purpose, TestPhoneInput, userId: null);

        var challenges = db.OtpChallenges.AsNoTracking().OrderBy(x => x.CreatedAt).ToList();
        Assert.Equal(2, challenges.Count);
        Assert.NotNull(challenges[0].ConsumedAt);
        Assert.Null(challenges[1].ConsumedAt);
    }

    [Fact]
    public async Task Verify_FiveWrongAttempts_AreRejected()
    {
        var (service, db, _, _) = Create(maxAttempts: 5);
        db.OtpChallenges.Add(CreateChallenge());
        await db.SaveChangesAsync();

        for (var i = 0; i < 5; i++)
        {
            await Assert.ThrowsAsync<OtpInvalidException>(
                () => service.VerifyAsync(Purpose, TestPhoneInput, "000000"));
        }

        await Assert.ThrowsAsync<OtpRateLimitedException>(
            () => service.VerifyAsync(Purpose, TestPhoneInput, TestOtp));
    }

    [Fact]
    public async Task Send_ReturnsAbsoluteDeadlines_MatchingStoredChallenge()
    {
        var (service, db, _, _) = Create(cooldownSeconds: 60);
        var before = DateTime.UtcNow;

        var dispatch = await service.SendAsync(Purpose, TestPhoneInput, userId: null);

        var stored = Assert.Single(db.OtpChallenges);
        Assert.Equal(DateTimeKind.Utc, dispatch.ExpiresAtUtc.Kind);
        Assert.Equal(stored.ExpiresAt, dispatch.ExpiresAtUtc);
        Assert.Equal(stored.LastSentAt!.Value.AddSeconds(60), dispatch.ResendAvailableAtUtc);
        Assert.InRange(dispatch.ExpiresAtUtc, before.AddMinutes(2), DateTime.UtcNow.AddMinutes(2));
    }

    [Fact]
    public async Task Send_Cooldown_ReportsRetryAfterSeconds()
    {
        var (service, _, _, _) = Create(cooldownSeconds: 60);
        await service.SendAsync(Purpose, TestPhoneInput, userId: null);

        var ex = await Assert.ThrowsAsync<OtpRateLimitedException>(
            () => service.SendAsync(Purpose, TestPhoneInput, userId: null));

        Assert.Equal(AuthErrorCodes.OtpRateLimited, ex.Code);
        Assert.InRange(ex.RetryAfterSeconds!.Value, 1, 60);
        Assert.Contains($"{ex.RetryAfterSeconds} seconds", ex.ClientMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Send_HourlyLimit_ReportsWhenTheWindowFrees()
    {
        var (service, db, _, _) = Create(maxSendsPerHour: 2);
        db.OtpChallenges.Add(CreateChallenge(createdAt: DateTime.UtcNow.AddMinutes(-10), code: "111111"));
        db.OtpChallenges.Add(CreateChallenge(createdAt: DateTime.UtcNow.AddMinutes(-5), code: "222222"));
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<OtpRateLimitedException>(
            () => service.SendAsync(Purpose, TestPhoneInput, userId: null));

        Assert.Equal(AuthErrorCodes.OtpRateLimited, ex.Code);
        Assert.InRange(ex.RetryAfterSeconds!.Value, 49 * 60, 50 * 60);
    }

    [Fact]
    public async Task Verify_WrongExpiredAndUsedCodes_ShareOneOtpInvalidShape()
    {
        var (service, db, _, _) = Create();
        db.OtpChallenges.Add(CreateChallenge());
        await db.SaveChangesAsync();

        var wrong = await Assert.ThrowsAsync<OtpInvalidException>(
            () => service.VerifyAsync(Purpose, TestPhoneInput, "000000"));
        await service.VerifyAsync(Purpose, TestPhoneInput, TestOtp);
        var used = await Assert.ThrowsAsync<OtpInvalidException>(
            () => service.VerifyAsync(Purpose, TestPhoneInput, TestOtp));

        foreach (var ex in new[] { wrong, used })
        {
            Assert.Equal(401, ex.StatusCode);
            Assert.Equal(AuthErrorCodes.OtpInvalid, ex.Code);
            Assert.Equal("Invalid or expired verification code.", ex.ClientMessage);
        }
    }

    [Fact]
    public async Task Verify_TooManyAttempts_UsesAttemptsExceededCode()
    {
        var (service, db, _, _) = Create(maxAttempts: 1);
        db.OtpChallenges.Add(CreateChallenge());
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<OtpInvalidException>(
            () => service.VerifyAsync(Purpose, TestPhoneInput, "000000"));
        var ex = await Assert.ThrowsAsync<OtpRateLimitedException>(
            () => service.VerifyAsync(Purpose, TestPhoneInput, TestOtp));

        Assert.Equal(AuthErrorCodes.OtpAttemptsExceeded, ex.Code);
    }

    [Fact]
    public void EstimateDispatch_UsesConfiguredWindows()
    {
        var (service, _, _, _) = Create(cooldownSeconds: 45);
        var before = DateTime.UtcNow;

        var estimate = service.EstimateDispatch();

        Assert.InRange(estimate.ExpiresAtUtc, before.AddMinutes(2), DateTime.UtcNow.AddMinutes(2));
        Assert.InRange(estimate.ResendAvailableAtUtc, before.AddSeconds(45), DateTime.UtcNow.AddSeconds(45));
    }

    [Fact]
    public void OtpService_Constructor_DependsOnISmsSender()
    {
        var parameterTypes = typeof(OtpService)
            .GetConstructors()
            .Single()
            .GetParameters()
            .Select(p => p.ParameterType)
            .ToArray();

        Assert.Contains(typeof(ISmsSender), parameterTypes);
        Assert.DoesNotContain(parameterTypes, t => t.Name.Contains("IOtpDelivery", StringComparison.Ordinal));
        Assert.DoesNotContain(parameterTypes, t => t.Name.Contains("ISmsService", StringComparison.Ordinal));
    }

    private static OtpChallengeEntity CreateChallenge(
        DateTime? expiresAt = null,
        DateTime? createdAt = null,
        Guid? userId = null,
        string code = TestOtp)
    {
        var created = createdAt ?? DateTime.UtcNow;
        return new OtpChallengeEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Purpose = Purpose,
            Destination = TestPhoneNormalized,
            CodeHash = OtpHashing.Sha256Hex(code),
            AttemptCount = 0,
            CreatedAt = created,
            ExpiresAt = expiresAt ?? created.AddMinutes(2),
            LastSentAt = created
        };
    }

    private static (
        OtpService Service,
        GatewayDbContext Db,
        FakeSmsSender Sms,
        ListLogger<OtpService> Logger) Create(
        int cooldownSeconds = 0,
        int maxSendsPerHour = 10,
        int maxAttempts = 5,
        bool otpEnabled = true,
        bool smsEnabled = true)
    {
        var options = new DbContextOptionsBuilder<GatewayDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var db = new GatewayDbContext(options);
        var sms = new FakeSmsSender();
        var logger = new ListLogger<OtpService>();

        var service = new OtpService(
            db,
            Options.Create(new OtpOptions
            {
                Enabled = otpEnabled,
                Length = 6,
                ExpirationMinutes = 2,
                ResendCooldownSeconds = cooldownSeconds,
                MaxAttempts = maxAttempts,
                MaxSendsPerHour = maxSendsPerHour,
                LinkTicketMinutes = 15
            }),
            sms,
            Options.Create(new SmsOptions
            {
                Enabled = smsEnabled,
                Provider = SmsOptions.ProviderMock
            }),
            logger);

        return (service, db, sms, logger);
    }

    private sealed class FakeSmsSender : ISmsSender
    {
        public int SendCount { get; private set; }
        public string? LastPhone { get; private set; }
        public string? LastCode { get; private set; }
        public Exception? Throw { get; set; }
        public TimeSpan Delay { get; set; } = TimeSpan.Zero;

        public async Task SendOtpAsync(
            string phoneNumber,
            string otpCode,
            CancellationToken cancellationToken = default)
        {
            if (Delay > TimeSpan.Zero)
                await Task.Delay(Delay, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            if (Throw is not null)
                throw Throw;

            SendCount++;
            LastPhone = phoneNumber;
            LastCode = otpCode;
        }
    }

    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
        }

        private sealed class NullScope : IDisposable
        {
            public static readonly NullScope Instance = new();
            public void Dispose() { }
        }
    }
}
