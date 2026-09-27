using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using DataPdAI.Gateway.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services.Sms;

/// <summary>
/// Production SMS.ir verify API client.
/// POST https://api.sms.ir/v1/send/verify — Header: X-API-KEY.
/// The API key and the OTP plaintext are never logged.
/// </summary>
public sealed class SmsIrSender : ISmsSender
{
    private const string GenericFailureMessage =
        "Unable to send verification code. Please try again later.";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = null,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _httpClient;
    private readonly SmsOptions _options;
    private readonly SmsIrResponseParser _responseParser;
    private readonly ILogger<SmsIrSender> _logger;

    [ActivatorUtilitiesConstructor]
    public SmsIrSender(
        HttpClient httpClient,
        IOptions<SmsOptions> options,
        ILogger<SmsIrSender> logger)
        : this(httpClient, options, new SmsIrResponseParser(), logger)
    {
    }

    public SmsIrSender(
        HttpClient httpClient,
        IOptions<SmsOptions> options,
        SmsIrResponseParser responseParser,
        ILogger<SmsIrSender> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _responseParser = responseParser;
        _logger = logger;
    }

    public async Task SendOtpAsync(
        string phoneNumber,
        string otpCode,
        CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
            throw new SmsDeliveryException(DisabledSmsSender.DisabledMessage);

        if (!_options.IsProductionReady)
            throw new SmsDeliveryException(GenericFailureMessage);

        if (string.IsNullOrWhiteSpace(otpCode))
            throw new SmsDeliveryException(GenericFailureMessage);

        var mobile = SmsIrMobileNormalizer.Normalize(phoneNumber);
        var maskedMobile = SmsIrMobileNormalizer.Mask(mobile);
        var requestId = Guid.NewGuid().ToString("N");

        using var request = BuildRequest(mobile, otpCode.Trim(), requestId);

        _logger.LogInformation(
            "SMS.ir send started requestId={RequestId} destinationMasked={DestinationMasked} templateId={TemplateId}",
            requestId,
            maskedMobile,
            _options.TemplateId);

        HttpResponseMessage response;
        try
        {
            // No retry: verify sends are not idempotent.
            response = await _httpClient.SendAsync(request, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("SMS.ir send canceled requestId={RequestId}", requestId);
            throw;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "SMS.ir send timed out requestId={RequestId}", requestId);
            throw new SmsDeliveryException(
                GenericFailureMessage,
                StatusCodes.Status503ServiceUnavailable,
                ex);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "SMS.ir transport failure requestId={RequestId}", requestId);
            throw new SmsDeliveryException(
                GenericFailureMessage,
                StatusCodes.Status503ServiceUnavailable,
                ex);
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var parsed = _responseParser.Parse(response, body);

            if (!parsed.Success)
            {
                _logger.LogError(
                    "SMS.ir rejected send requestId={RequestId} httpStatus={HttpStatus} providerStatus={ProviderStatus} providerMessage={ProviderMessage} bodyLength={BodyLength}",
                    requestId,
                    parsed.HttpStatusCode,
                    parsed.ProviderStatus,
                    parsed.ProviderMessage ?? "(none)",
                    body.Length);

                throw new SmsDeliveryException(GenericFailureMessage);
            }

            _logger.LogInformation(
                "SMS.ir send succeeded requestId={RequestId} httpStatus={HttpStatus} providerStatus={ProviderStatus} messageId={MessageId}",
                requestId,
                parsed.HttpStatusCode,
                parsed.ProviderStatus,
                parsed.MessageId);
        }
    }

    private HttpRequestMessage BuildRequest(string mobile, string otpCode, string requestId)
    {
        var baseUrl = string.IsNullOrWhiteSpace(_options.BaseUrl)
            ? SmsOptions.DefaultSmsIrBaseUrl
            : _options.BaseUrl.Trim().TrimEnd('/');

        var endpoint = new Uri($"{baseUrl}{SmsOptions.DefaultSmsIrVerifyPath}", UriKind.Absolute);
        var payload = new SmsIrVerifyRequest
        {
            Mobile = mobile,
            TemplateId = _options.TemplateId!.Value,
            Parameters =
            [
                new SmsIrVerifyParameter
                {
                    Name = string.IsNullOrWhiteSpace(_options.TemplateParameterName)
                        ? "Code"
                        : _options.TemplateParameterName.Trim(),
                    Value = otpCode
                }
            ]
        };

        var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(payload, JsonOptions),
                Encoding.UTF8,
                "application/json")
        };

        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/plain"));
        request.Headers.TryAddWithoutValidation("X-API-KEY", _options.ApiKey);
        request.Headers.TryAddWithoutValidation("X-Request-Id", requestId);
        return request;
    }
}
