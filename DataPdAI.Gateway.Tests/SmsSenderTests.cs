using System.Net;
using System.Text;
using System.Text.Json;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Services.Sms;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Tests;

public sealed class SmsSenderTests
{
    private const string TestApiKey = "sms-ir-test-api-key";
    private const string TestOtp = "654321";
    private const string TestPhoneInput = "09121234567";
    private const string TestPhoneNormalized = "9121234567";

    [Fact]
    public async Task DisabledSmsSender_ThrowsWithoutCallingProvider()
    {
        var sender = new DisabledSmsSender();

        var ex = await Assert.ThrowsAsync<SmsDeliveryException>(
            () => sender.SendOtpAsync(TestPhoneInput, TestOtp));

        Assert.Equal(DisabledSmsSender.DisabledMessage, ex.Message);
    }

    [Fact]
    public async Task LocalFileSmsSender_WritesInbox_InDevelopment()
    {
        var root = Path.Combine(Path.GetTempPath(), "datapdai-sms-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var sender = new LocalFileSmsSender(new StubWebHostEnvironment("Development", root));

            await sender.SendOtpAsync(TestPhoneNormalized, TestOtp);

            var outbox = Path.GetFullPath(Path.Combine(root, "../../.local/sms-outbox.jsonl"));
            Assert.True(File.Exists(outbox));
            var line = (await File.ReadAllTextAsync(outbox)).Trim();
            using var doc = JsonDocument.Parse(line);
            Assert.Equal(TestPhoneNormalized, doc.RootElement.GetProperty("phone").GetString());
            Assert.Equal(TestOtp, doc.RootElement.GetProperty("code").GetString());
        }
        finally
        {
            TryDelete(root);
            TryDelete(Path.GetFullPath(Path.Combine(root, "../../.local")));
        }
    }

    [Fact]
    public void LocalFileSmsSender_RejectsNonDevelopment()
    {
        Assert.Throws<InvalidOperationException>(
            () => new LocalFileSmsSender(new StubWebHostEnvironment("Production", Path.GetTempPath())));
    }

    [Fact]
    public void SmsIrResponseParser_AcceptsSuccessfulPayload()
    {
        var parser = new SmsIrResponseParser();
        using var response = new HttpResponseMessage(HttpStatusCode.OK);
        var parsed = parser.Parse(
            response,
            """{"status":1,"message":"موفق","data":{"messageId":42,"cost":1.0}}""");

        Assert.True(parsed.Success);
        Assert.Equal(200, parsed.HttpStatusCode);
        Assert.Equal(1, parsed.ProviderStatus);
        Assert.Equal(42, parsed.MessageId);
    }

    [Fact]
    public void SmsIrResponseParser_RejectsLogicalFailure()
    {
        var parser = new SmsIrResponseParser();
        using var response = new HttpResponseMessage(HttpStatusCode.OK);
        var parsed = parser.Parse(response, """{"status":0,"message":"invalid template"}""");

        Assert.False(parsed.Success);
        Assert.Equal(0, parsed.ProviderStatus);
        Assert.Equal("invalid template", parsed.ProviderMessage);
    }

    [Fact]
    public void SmsIrResponseParser_RejectsNonSuccessHttpStatus()
    {
        var parser = new SmsIrResponseParser();
        using var response = new HttpResponseMessage(HttpStatusCode.Unauthorized);
        var parsed = parser.Parse(response, """{"status":0,"message":"auth failed"}""");

        Assert.False(parsed.Success);
        Assert.Equal(401, parsed.HttpStatusCode);
    }

    [Fact]
    public async Task SmsIrSender_SuccessfulResponse_SendsExpectedRequest()
    {
        var handler = new StubHttpHandler
        {
            Status = HttpStatusCode.OK,
            Body = """{"status":1,"message":"موفق","data":{"messageId":1,"cost":1.0}}"""
        };
        var logger = new ListLogger<SmsIrSender>();
        var sender = CreateSmsIrSender(handler, logger);

        await sender.SendOtpAsync(TestPhoneInput, TestOtp);

        Assert.Equal(1, handler.CallCount);
        Assert.Equal("https://api.sms.ir/v1/send/verify", handler.RequestUri);
        Assert.Equal(TestApiKey, handler.ApiKeyHeaderValues!.Single());

        using var document = JsonDocument.Parse(handler.RequestBody!);
        var root = document.RootElement;
        Assert.Equal(TestPhoneNormalized, root.GetProperty("mobile").GetString());
        Assert.Equal(704589, root.GetProperty("templateId").GetInt32());

        var parameter = root.GetProperty("parameters")[0];
        Assert.Equal("Code", parameter.GetProperty("name").GetString());
        Assert.Equal(TestOtp, parameter.GetProperty("value").GetString());

        Assert.DoesNotContain(logger.Messages, m => m.Contains(TestApiKey, StringComparison.Ordinal));
        Assert.DoesNotContain(logger.Messages, m => m.Contains(TestOtp, StringComparison.Ordinal));
        Assert.DoesNotContain(logger.Messages, m => m.Contains(TestPhoneNormalized, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SmsIrSender_NonSuccessHttpStatus_ThrowsWithoutApiKey()
    {
        var handler = new StubHttpHandler
        {
            Status = HttpStatusCode.Unauthorized,
            Body = """{"status":0,"message":"auth failed"}"""
        };
        var logger = new ListLogger<SmsIrSender>();
        var sender = CreateSmsIrSender(handler, logger);

        var ex = await Assert.ThrowsAsync<SmsDeliveryException>(
            () => sender.SendOtpAsync(TestPhoneInput, TestOtp));

        Assert.Equal(1, handler.CallCount);
        Assert.DoesNotContain(TestApiKey, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(TestOtp, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(logger.Messages, m => m.Contains(TestApiKey, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SmsIrSender_ProviderLogicalFailure_Throws()
    {
        var handler = new StubHttpHandler
        {
            Status = HttpStatusCode.OK,
            Body = """{"status":0,"message":"invalid template"}"""
        };
        var sender = CreateSmsIrSender(handler, new ListLogger<SmsIrSender>());

        var ex = await Assert.ThrowsAsync<SmsDeliveryException>(
            () => sender.SendOtpAsync(TestPhoneInput, TestOtp));

        Assert.Equal(1, handler.CallCount);
        Assert.DoesNotContain(TestApiKey, ex.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SmsIrSender_PassesCancellationToken()
    {
        var handler = new StubHttpHandler
        {
            Status = HttpStatusCode.OK,
            Body = """{"status":1,"message":"موفق","data":{"messageId":1,"cost":1.0}}"""
        };
        var sender = CreateSmsIrSender(handler, new ListLogger<SmsIrSender>());
        using var cts = new CancellationTokenSource();

        await sender.SendOtpAsync(TestPhoneInput, TestOtp, cts.Token);

        Assert.True(handler.CancellationTokenWasProvided);
        Assert.False(handler.ObservedToken.IsCancellationRequested);
    }

    [Fact]
    public async Task SmsIrSender_HonorsCancellation()
    {
        var handler = new StubHttpHandler { Delay = Timeout.InfiniteTimeSpan };
        var sender = CreateSmsIrSender(handler, new ListLogger<SmsIrSender>());
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => sender.SendOtpAsync(TestPhoneInput, TestOtp, cts.Token));
    }

    [Fact]
    public async Task SmsIrSender_Disabled_DoesNotCallHttp()
    {
        var handler = new StubHttpHandler();
        var options = CreateSmsOptions();
        options.Enabled = false;
        var sender = CreateSmsIrSender(handler, new ListLogger<SmsIrSender>(), options);

        await Assert.ThrowsAsync<SmsDeliveryException>(
            () => sender.SendOtpAsync(TestPhoneInput, TestOtp));

        Assert.Equal(0, handler.CallCount);
    }

    private static SmsIrSender CreateSmsIrSender(
        StubHttpHandler handler,
        ILogger<SmsIrSender> logger,
        SmsOptions? options = null)
    {
        return new SmsIrSender(
            new HttpClient(handler),
            Options.Create(options ?? CreateSmsOptions()),
            new SmsIrResponseParser(),
            logger);
    }

    private static SmsOptions CreateSmsOptions() => new()
    {
        Enabled = true,
        Provider = SmsOptions.ProviderSmsIr,
        BaseUrl = SmsOptions.DefaultSmsIrBaseUrl,
        ApiKey = TestApiKey,
        TemplateId = 704589,
        TemplateParameterName = "Code",
        TimeoutSeconds = 15
    };

    private static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
            else if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Best-effort cleanup for temp outbox paths.
        }
    }

    private sealed class StubWebHostEnvironment : IWebHostEnvironment
    {
        public StubWebHostEnvironment(string environmentName, string contentRootPath)
        {
            EnvironmentName = environmentName;
            ContentRootPath = contentRootPath;
        }

        public string EnvironmentName { get; set; }
        public string ApplicationName { get; set; } = "DataPdAI.Gateway.Tests";
        public string WebRootPath { get; set; } = ".";
        public string ContentRootPath { get; set; }
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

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
