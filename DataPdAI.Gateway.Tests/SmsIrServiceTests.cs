using System.Net;
using System.Text;
using System.Text.Json;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Tests;

public sealed class SmsIrServiceTests
{
    private const string TestApiKey = "sms-ir-test-api-key";
    private const string TestOtp = "654321";
    private const string TestPhone = "09121234567";
    private const string TestTemplateId = "704589";

    [Fact]
    public async Task SendOtpAsync_SuccessfulResponse_SendsExpectedRequest()
    {
        var handler = new StubHttpHandler
        {
            Status = HttpStatusCode.OK,
            Body = """{"status":1,"message":"موفق","data":{"messageId":1,"cost":1.0}}"""
        };
        var logger = new ListLogger<SmsIrService>();
        var service = CreateService(handler, logger);

        await service.SendOtpAsync(TestPhone, TestOtp);

        Assert.Equal(1, handler.CallCount);
        Assert.Equal("https://api.sms.ir/v1/send/verify", handler.RequestUri);
        Assert.Equal(TestApiKey, handler.ApiKeyHeaderValues!.Single());

        using var document = JsonDocument.Parse(handler.RequestBody!);
        var root = document.RootElement;
        Assert.Equal(TestPhone, root.GetProperty("mobile").GetString());
        Assert.Equal(704589, root.GetProperty("templateId").GetInt32());

        var parameter = root.GetProperty("parameters")[0];
        Assert.Equal("CODE", parameter.GetProperty("name").GetString());
        Assert.Equal(TestOtp, parameter.GetProperty("value").GetString());

        Assert.DoesNotContain(logger.Messages, m => m.Contains(TestApiKey, StringComparison.Ordinal));
        Assert.DoesNotContain(logger.Messages, m => m.Contains(TestOtp, StringComparison.Ordinal));
        Assert.DoesNotContain(logger.Messages, m => m.Contains(TestPhone, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SendOtpAsync_NonSuccessHttpStatus_ThrowsWithoutApiKey()
    {
        var handler = new StubHttpHandler
        {
            Status = HttpStatusCode.Unauthorized,
            Body = """{"status":0,"message":"auth failed"}"""
        };
        var logger = new ListLogger<SmsIrService>();
        var service = CreateService(handler, logger);

        var ex = await Assert.ThrowsAsync<SmsProviderException>(
            () => service.SendOtpAsync(TestPhone, TestOtp));

        Assert.Equal(1, handler.CallCount);
        Assert.Equal(401, ex.StatusCode);
        Assert.DoesNotContain(TestApiKey, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(TestOtp, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(logger.Messages, m => m.Contains(TestApiKey, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SendOtpAsync_ProviderLogicalFailure_Throws()
    {
        var handler = new StubHttpHandler
        {
            Status = HttpStatusCode.OK,
            Body = """{"status":0,"message":"invalid template"}"""
        };
        var service = CreateService(handler, new ListLogger<SmsIrService>());

        var ex = await Assert.ThrowsAsync<SmsProviderException>(
            () => service.SendOtpAsync(TestPhone, TestOtp));

        Assert.Equal(1, handler.CallCount);
        Assert.DoesNotContain(TestApiKey, ex.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendOtpAsync_PassesCancellationToken()
    {
        var handler = new StubHttpHandler
        {
            Status = HttpStatusCode.OK,
            Body = """{"status":1,"message":"موفق","data":{"messageId":1,"cost":1.0}}"""
        };
        var service = CreateService(handler, new ListLogger<SmsIrService>());
        using var cts = new CancellationTokenSource();

        await service.SendOtpAsync(TestPhone, TestOtp, cts.Token);

        Assert.True(handler.CancellationTokenWasProvided);
        Assert.False(handler.ObservedToken.IsCancellationRequested);
    }

    [Fact]
    public async Task SendOtpAsync_HonorsCancellation()
    {
        var handler = new StubHttpHandler { Delay = Timeout.InfiniteTimeSpan };
        var service = CreateService(handler, new ListLogger<SmsIrService>());
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.SendOtpAsync(TestPhone, TestOtp, cts.Token));
    }

    [Fact]
    public async Task SendOtpAsync_Disabled_DoesNotCallHttp()
    {
        var handler = new StubHttpHandler();
        var options = CreateOptions();
        options.Enabled = false;
        var service = CreateService(handler, new ListLogger<SmsIrService>(), options);

        await Assert.ThrowsAsync<SmsProviderException>(
            () => service.SendOtpAsync(TestPhone, TestOtp));

        Assert.Equal(0, handler.CallCount);
    }

    private static SmsIrService CreateService(
        StubHttpHandler handler,
        ILogger<SmsIrService> logger,
        SmsOptions? options = null)
    {
        return new SmsIrService(
            new HttpClient(handler),
            Options.Create(options ?? CreateOptions()),
            logger);
    }

    private static SmsOptions CreateOptions() => new()
    {
        Enabled = true,
        Provider = "SmsIr",
        BaseUrl = "https://api.sms.ir",
        ApiKey = TestApiKey,
        OtpTemplateId = TestTemplateId,
        OtpExpirationMinutes = 2,
        ResendCooldownSeconds = 60,
        MaxAttempts = 5,
        DailyLimitPerPhone = 10
    };

    private sealed class StubHttpHandler : HttpMessageHandler
    {
        public int CallCount { get; private set; }
        public string? RequestUri { get; private set; }
        public string? RequestBody { get; private set; }
        public IReadOnlyList<string>? ApiKeyHeaderValues { get; private set; }
        public bool CancellationTokenWasProvided { get; private set; }
        public CancellationToken ObservedToken { get; private set; }
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public string Body { get; set; } = """{"status":1,"message":"موفق"}""";
        public TimeSpan Delay { get; set; } = TimeSpan.Zero;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            CallCount++;
            RequestUri = request.RequestUri?.ToString();
            RequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            ApiKeyHeaderValues = request.Headers.TryGetValues("X-API-KEY", out var values)
                ? values.ToArray()
                : null;
            CancellationTokenWasProvided = cancellationToken.CanBeCanceled;
            ObservedToken = cancellationToken;

            if (Delay > TimeSpan.Zero)
                await Task.Delay(Delay, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            return new HttpResponseMessage(Status)
            {
                Content = new StringContent(Body, Encoding.UTF8, "application/json")
            };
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
