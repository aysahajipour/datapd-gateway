using System.IdentityModel.Tokens.Jwt;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Tests;

public sealed class OtpServiceTests
{
    private const string TestPhone = "09121234567";
    private const string TestOtp = "123456";

    [Fact]
    public void PhoneNormalizer_NormalizesIranianFormats()
    {
        Assert.True(PhoneNormalizer.TryNormalize("09121234567", out var a));
        Assert.True(PhoneNormalizer.TryNormalize("+989121234567", out var b));
        Assert.True(PhoneNormalizer.TryNormalize("989121234567", out var c));
        Assert.Equal("09121234567", a);
        Assert.Equal(a, b);
        Assert.Equal(a, c);
        Assert.Equal("09*****4567", PhoneNormalizer.Mask(a));
        Assert.False(PhoneNormalizer.TryNormalize("12345", out _));
    }

    [Fact]
    public void OtpGenerator_CreatesRequestedLength()
    {
        var code = OtpGenerator.CreateNumericCode(6);
        Assert.Equal(6, code.Length);
        Assert.True(code.All(char.IsDigit));
    }

    [Fact]
    public async Task Request_StoresHashOnly_AndSendsSixDigitCode()
    {
        var (service, db, delivery, logger) = Create();
        await SeedUserAsync(db);

        var result = await service.RequestAsync(TestPhone);

        Assert.True(result.Success);
        Assert.Equal(OtpService.GenericRequestMessage, result.Message);
        Assert.DoesNotContain(delivery.LastCode!, result.Message, StringComparison.Ordinal);
        Assert.Equal(6, delivery.LastCode!.Length);
        Assert.True(delivery.LastCode.All(char.IsDigit));
        Assert.Equal("09121234567", delivery.LastPhone);

        var stored = Assert.Single(db.OtpCodes);
        Assert.Equal(ApiKeyHasher.ComputeHash(delivery.LastCode), stored.CodeHash);
        Assert.NotEqual(delivery.LastCode, stored.CodeHash);
        Assert.DoesNotContain(logger.Messages, m => m.Contains(delivery.LastCode, StringComparison.Ordinal));
        Assert.DoesNotContain(logger.Messages, m => m.Contains(TestPhone, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Verify_ExpiredOtp_IsRejected()
    {
        var (service, db, _, _) = Create();
        await SeedUserAsync(db);
        db.OtpCodes.Add(CreateChallenge(expiresAt: DateTime.UtcNow.AddMinutes(-1)));
        await db.SaveChangesAsync();

        var result = await service.VerifyAsync(TestPhone, TestOtp);

        Assert.False(result.Success);
        Assert.Equal(401, result.StatusCode);
        Assert.Null(result.Token);
    }

    [Fact]
    public async Task Verify_WrongCode_IncrementsAttempts_ThenBlocks()
    {
        var (service, db, _, _) = Create(maxAttempts: 2);
        await SeedUserAsync(db);
        db.OtpCodes.Add(CreateChallenge(maxAttempts: 2));
        await db.SaveChangesAsync();

        var first = await service.VerifyAsync(TestPhone, "000000");
        var second = await service.VerifyAsync(TestPhone, "000000");
        var third = await service.VerifyAsync(TestPhone, TestOtp);

        Assert.Equal(401, first.StatusCode);
        Assert.Equal(401, second.StatusCode);
        Assert.Equal(429, third.StatusCode);

        var stored = Assert.Single(db.OtpCodes.AsNoTracking());
        Assert.Equal(2, stored.Attempts);
        Assert.Null(stored.UsedAt);
    }

    [Fact]
    public async Task Verify_Success_MarksUsed_VerifiesPhone_ReturnsJwt_AndRejectsReuse()
    {
        var (service, db, _, _) = Create();
        var user = await SeedUserAsync(db);
        db.OtpCodes.Add(CreateChallenge(userId: user.Id));
        await db.SaveChangesAsync();

        var result = await service.VerifyAsync(TestPhone, TestOtp);

        Assert.True(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.Token));
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(result.Token);
        Assert.Equal(user.Id.ToString(), jwt.Subject is { Length: > 0 } ? jwt.Subject : jwt.Claims.First(c => c.Type.Contains("nameidentifier", StringComparison.OrdinalIgnoreCase)).Value);

        var stored = Assert.Single(db.OtpCodes.AsNoTracking());
        Assert.NotNull(stored.UsedAt);

        var refreshed = await db.Users.AsNoTracking().SingleAsync();
        Assert.True(refreshed.PhoneVerified);
        Assert.NotNull(refreshed.LastLogin);

        var reuse = await service.VerifyAsync(TestPhone, TestOtp);
        Assert.False(reuse.Success);
        Assert.Equal(401, reuse.StatusCode);
    }

    [Fact]
    public async Task Request_EnforcesResendCooldown()
    {
        var (service, db, delivery, _) = Create(cooldownSeconds: 60);
        await SeedUserAsync(db);

        var first = await service.RequestAsync(TestPhone);
        var second = await service.RequestAsync(TestPhone);

        Assert.True(first.Success);
        Assert.Equal(429, second.StatusCode);
        Assert.Equal(1, delivery.SendCount);
        Assert.Equal(1, db.OtpCodes.Count());
    }

    [Fact]
    public async Task Request_EnforcesDailyLimit()
    {
        var (service, db, _, _) = Create(dailyLimit: 2);
        await SeedUserAsync(db);

        db.OtpCodes.Add(CreateChallenge(createdAt: DateTime.UtcNow.AddMinutes(-10)));
        db.OtpCodes.Add(CreateChallenge(createdAt: DateTime.UtcNow.AddMinutes(-5), code: "654321"));
        await db.SaveChangesAsync();

        var result = await service.RequestAsync(TestPhone);

        Assert.Equal(429, result.StatusCode);
    }

    [Fact]
    public async Task Request_DeliveryFailure_RollsBackOtpRecord()
    {
        var (service, db, delivery, _) = Create();
        delivery.Throw = new InvalidOperationException("delivery failed");
        await SeedUserAsync(db);

        var result = await service.RequestAsync(TestPhone);

        Assert.Equal(503, result.StatusCode);
        Assert.Empty(db.OtpCodes);
    }

    [Fact]
    public async Task Request_PropagatesCancellation()
    {
        var (service, _, delivery, _) = Create();
        delivery.Delay = Timeout.InfiniteTimeSpan;
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.RequestAsync(TestPhone, cts.Token));
    }

    [Fact]
    public async Task Verify_UnknownUser_DoesNotReturnToken()
    {
        var (service, db, _, _) = Create();
        db.OtpCodes.Add(CreateChallenge());
        await db.SaveChangesAsync();

        var result = await service.VerifyAsync(TestPhone, TestOtp);

        Assert.False(result.Success);
        Assert.Null(result.Token);
        Assert.Equal(401, result.StatusCode);
        Assert.NotNull(db.OtpCodes.Single().UsedAt);
    }

    [Fact]
    public async Task Request_UnknownPhone_ReturnsGenericSuccess()
    {
        var (service, _, delivery, _) = Create();

        var result = await service.RequestAsync(TestPhone);

        Assert.True(result.Success);
        Assert.Equal(OtpService.GenericRequestMessage, result.Message);
        Assert.Equal(1, delivery.SendCount);
        Assert.DoesNotContain(delivery.LastCode!, result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Verify_FiveWrongAttempts_AreRejected()
    {
        var (service, db, _, _) = Create(maxAttempts: 5);
        await SeedUserAsync(db);
        db.OtpCodes.Add(CreateChallenge(maxAttempts: 5));
        await db.SaveChangesAsync();

        for (var i = 0; i < 5; i++)
        {
            var attempt = await service.VerifyAsync(TestPhone, "000000");
            Assert.Equal(401, attempt.StatusCode);
        }

        var blocked = await service.VerifyAsync(TestPhone, TestOtp);
        Assert.Equal(429, blocked.StatusCode);
    }

    private static async Task<UserEntity> SeedUserAsync(GatewayDbContext db)
    {
        var user = new UserEntity
        {
            Id = Guid.NewGuid(),
            Email = "otp-user@example.com",
            Name = "Otp User",
            PasswordHash = "hash",
            PhoneNumber = TestPhone,
            PhoneVerified = false,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private static OtpCodeEntity CreateChallenge(
        DateTime? expiresAt = null,
        DateTime? createdAt = null,
        Guid? userId = null,
        string code = TestOtp,
        int maxAttempts = 5)
    {
        var created = createdAt ?? DateTime.UtcNow;
        return new OtpCodeEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            PhoneNumber = TestPhone,
            CodeHash = ApiKeyHasher.ComputeHash(code),
            CreatedAt = created,
            ExpiresAt = expiresAt ?? created.AddMinutes(2),
            Attempts = 0,
            MaxAttempts = maxAttempts,
            RequestId = Guid.NewGuid()
        };
    }

    private static (OtpService Service, GatewayDbContext Db, FakeOtpDeliveryService Delivery, ListLogger<OtpService> Logger) Create(
        int cooldownSeconds = 0,
        int dailyLimit = 10,
        int maxAttempts = 5)
    {
        var options = new DbContextOptionsBuilder<GatewayDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var db = new GatewayDbContext(options);
        var delivery = new FakeOtpDeliveryService();
        var logger = new ListLogger<OtpService>();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "test-gateway-signing-key-that-is-long-enough!",
                ["Jwt:Issuer"] = "DataPdAI.Gateway",
                ["Jwt:Audience"] = "DataPdAI.Gateway.Admin",
                ["Jwt:DurationInMinutes"] = "15"
            })
            .Build();

        var service = new OtpService(
            db,
            delivery,
            new JwtService(configuration),
            Options.Create(new OtpOptions
            {
                Length = 6,
                ExpirationMinutes = 2,
                ResendCooldownSeconds = cooldownSeconds,
                MaxAttempts = maxAttempts,
                DailyLimitPerPhone = dailyLimit,
                DeliveryProvider = "Development"
            }),
            logger);

        return (service, db, delivery, logger);
    }

    private sealed class FakeOtpDeliveryService : IOtpDeliveryService
    {
        public int SendCount { get; private set; }
        public string? LastPhone { get; private set; }
        public string? LastCode { get; private set; }
        public Exception? Throw { get; set; }
        public TimeSpan Delay { get; set; } = TimeSpan.Zero;

        public async Task SendAsync(
            string phoneNumber,
            string code,
            CancellationToken cancellationToken = default)
        {
            if (Delay > TimeSpan.Zero)
                await Task.Delay(Delay, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            if (Throw is not null)
                throw Throw;

            SendCount++;
            LastPhone = phoneNumber;
            LastCode = code;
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
