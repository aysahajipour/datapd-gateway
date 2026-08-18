using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Controllers;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Tests;

public sealed class OtpDeliveryTests
{
    private const string TestPhone = "09121234567";
    private const string TestOtp = "654321";

    [Fact]
    public async Task DevelopmentProvider_SendsWithoutHttp_AndStoresCode()
    {
        var store = new InMemoryDevelopmentOtpStore();
        var logger = new ListLogger<DevelopmentOtpDeliveryService>();
        var service = new DevelopmentOtpDeliveryService(
            store,
            Options.Create(new OtpOptions { ExpirationMinutes = 2 }),
            new StubHostEnvironment("Development"),
            logger);

        await service.SendAsync(TestPhone, TestOtp);

        Assert.True(store.TryGet(TestPhone, out var entry));
        Assert.Equal(TestOtp, entry!.Code);
        Assert.Contains(logger.Messages, m => m.Contains("Development OTP generated for phone", StringComparison.Ordinal));
        Assert.Contains(logger.Messages, m => m.Contains(TestOtp, StringComparison.Ordinal));
        Assert.DoesNotContain(logger.Messages, m => m.Contains(TestPhone, StringComparison.Ordinal));
    }

    [Fact]
    public async Task DevelopmentProvider_DoesNotLogRawOtp_OutsideDevelopment()
    {
        var store = new InMemoryDevelopmentOtpStore();
        var logger = new ListLogger<DevelopmentOtpDeliveryService>();
        var service = new DevelopmentOtpDeliveryService(
            store,
            Options.Create(new OtpOptions { ExpirationMinutes = 2 }),
            new StubHostEnvironment("Production"),
            logger);

        await service.SendAsync(TestPhone, TestOtp);

        Assert.True(store.TryGet(TestPhone, out _));
        Assert.DoesNotContain(logger.Messages, m => m.Contains(TestOtp, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SmsIrAdapter_DelegatesToISmsService()
    {
        var sms = new RecordingSmsService();
        var adapter = new SmsIrOtpDeliveryService(sms);

        await adapter.SendAsync(TestPhone, TestOtp);

        Assert.Equal(1, sms.SendCount);
        Assert.Equal(TestPhone, sms.LastPhone);
        Assert.Equal(TestOtp, sms.LastCode);
    }

    [Fact]
    public void OtpService_Constructor_DependsOnIOtpDeliveryService()
    {
        var parameter = typeof(OtpService)
            .GetConstructors()
            .Single()
            .GetParameters()
            .Select(p => p.ParameterType);

        Assert.Contains(typeof(IOtpDeliveryService), parameter);
        Assert.DoesNotContain(typeof(ISmsService), parameter);
        Assert.DoesNotContain(typeof(SmsIrService), parameter);
        Assert.DoesNotContain(typeof(HttpClient), parameter);
    }

    [Fact]
    public async Task DevLatestEndpoint_ReturnsActiveOtp_InDevelopment()
    {
        var db = CreateDb();
        db.OtpCodes.Add(new OtpCodeEntity
        {
            Id = Guid.NewGuid(),
            PhoneNumber = TestPhone,
            CodeHash = ApiKeyHasher.ComputeHash(TestOtp),
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddMinutes(2),
            Attempts = 0,
            MaxAttempts = 5,
            RequestId = Guid.NewGuid()
        });
        await db.SaveChangesAsync();

        var store = new InMemoryDevelopmentOtpStore();
        store.Put(TestPhone, TestOtp, DateTime.UtcNow.AddMinutes(2));
        var controller = new DevOtpController(new StubHostEnvironment("Development"), store, db);

        var result = await controller.Latest(TestPhone, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
        Assert.Contains(TestOtp, json, StringComparison.Ordinal);
        Assert.DoesNotContain(TestPhone, json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DevLatestEndpoint_ReturnsNotFound_InProduction()
    {
        var db = CreateDb();
        var store = new InMemoryDevelopmentOtpStore();
        store.Put(TestPhone, TestOtp, DateTime.UtcNow.AddMinutes(2));
        var controller = new DevOtpController(new StubHostEnvironment("Production"), store, db);

        var result = await controller.Latest(TestPhone, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task DevLatestEndpoint_HidesUsedOrExpiredOtp()
    {
        var db = CreateDb();
        db.OtpCodes.Add(new OtpCodeEntity
        {
            Id = Guid.NewGuid(),
            PhoneNumber = TestPhone,
            CodeHash = ApiKeyHasher.ComputeHash(TestOtp),
            CreatedAt = DateTime.UtcNow.AddMinutes(-5),
            ExpiresAt = DateTime.UtcNow.AddMinutes(-1),
            Attempts = 0,
            MaxAttempts = 5,
            UsedAt = DateTime.UtcNow.AddMinutes(-1),
            RequestId = Guid.NewGuid()
        });
        await db.SaveChangesAsync();

        var store = new InMemoryDevelopmentOtpStore();
        store.Put(TestPhone, TestOtp, DateTime.UtcNow.AddMinutes(2));
        var controller = new DevOtpController(new StubHostEnvironment("Development"), store, db);

        var result = await controller.Latest(TestPhone, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    private static GatewayDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<GatewayDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new GatewayDbContext(options);
    }

    private sealed class RecordingSmsService : ISmsService
    {
        public int SendCount { get; private set; }
        public string? LastPhone { get; private set; }
        public string? LastCode { get; private set; }

        public Task SendOtpAsync(string phoneNumber, string code, CancellationToken cancellationToken = default)
        {
            SendCount++;
            LastPhone = phoneNumber;
            LastCode = code;
            return Task.CompletedTask;
        }
    }

    private sealed class StubHostEnvironment : IHostEnvironment
    {
        public StubHostEnvironment(string environmentName) => EnvironmentName = environmentName;

        public string EnvironmentName { get; set; }
        public string ApplicationName { get; set; } = "DataPdAI.Gateway.Tests";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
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
