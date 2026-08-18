using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;

public sealed class SmsProviderException : Exception
{
    public int StatusCode { get; }

    public SmsProviderException(string message, int statusCode = 503, Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
    }
}

/// <summary>
/// SMS.ir verify API: POST {BaseUrl}/v1/send/verify with X-API-KEY.
/// Official contract: mobile, templateId, parameters[{name,value}].
/// Template DataPdAI Login OTP uses #CODE#.
/// </summary>
public sealed class SmsIrService : ISmsService
{
    public const string VerifyPath = "/v1/send/verify";
    public const string TemplateParameterName = "CODE";

    private const string GenericFailureMessage = "Unable to send verification SMS.";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _httpClient;
    private readonly SmsOptions _options;
    private readonly ILogger<SmsIrService> _logger;

    public SmsIrService(
        HttpClient httpClient,
        IOptions<SmsOptions> options,
        ILogger<SmsIrService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendOtpAsync(
        string phoneNumber,
        string code,
        CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
            throw new SmsProviderException("SMS provider is disabled.");

        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new SmsProviderException(GenericFailureMessage);

        if (!int.TryParse(_options.OtpTemplateId, out var templateId) || templateId <= 0)
            throw new SmsProviderException(GenericFailureMessage);

        if (string.IsNullOrWhiteSpace(phoneNumber))
            throw new SmsProviderException("Phone number is required.", 400);

        if (string.IsNullOrWhiteSpace(code))
            throw new SmsProviderException("OTP code is required.", 400);

        var mobile = phoneNumber.Trim();
        var requestId = Guid.NewGuid().ToString("N");
        using var request = BuildRequest(mobile, code.Trim(), templateId, requestId);

        _logger.LogInformation(
            "SMS.ir OTP send started requestId={RequestId} destinationMasked={DestinationMasked} templateId={TemplateId}",
            requestId,
            MaskMobile(mobile),
            templateId);

        HttpResponseMessage response;
        try
        {
            // No retry: OTP delivery is not idempotent.
            response = await _httpClient.SendAsync(request, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("SMS.ir OTP send canceled requestId={RequestId}", requestId);
            throw;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "SMS.ir OTP send timed out requestId={RequestId}", requestId);
            throw new SmsProviderException(GenericFailureMessage, 503, ex);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "SMS.ir OTP transport failure requestId={RequestId}", requestId);
            throw new SmsProviderException(GenericFailureMessage, 503, ex);
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError(
                    "SMS.ir OTP send failed requestId={RequestId} httpStatus={HttpStatus} bodyLength={BodyLength}",
                    requestId,
                    (int)response.StatusCode,
                    body.Length);

                throw new SmsProviderException(GenericFailureMessage, (int)response.StatusCode);
            }

            if (!IsProviderSuccess(body))
            {
                _logger.LogError(
                    "SMS.ir OTP provider rejected requestId={RequestId} httpStatus={HttpStatus} bodyLength={BodyLength}",
                    requestId,
                    (int)response.StatusCode,
                    body.Length);

                throw new SmsProviderException(GenericFailureMessage);
            }

            _logger.LogInformation(
                "SMS.ir OTP send succeeded requestId={RequestId} httpStatus={HttpStatus}",
                requestId,
                (int)response.StatusCode);
        }
    }

    private HttpRequestMessage BuildRequest(string mobile, string code, int templateId, string requestId)
    {
        var baseUrl = string.IsNullOrWhiteSpace(_options.BaseUrl)
            ? "https://api.sms.ir"
            : _options.BaseUrl.Trim().TrimEnd('/');

        var payload = new SmsIrVerifyRequest
        {
            Mobile = mobile,
            TemplateId = templateId,
            Parameters =
            [
                new SmsIrVerifyParameter
                {
                    Name = TemplateParameterName,
                    Value = code
                }
            ]
        };

        var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}{VerifyPath}")
        {
            Content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8, "application/json")
        };

        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/plain"));
        request.Headers.TryAddWithoutValidation("X-API-KEY", _options.ApiKey);
        request.Headers.TryAddWithoutValidation("X-Request-Id", requestId);
        return request;
    }

    private static bool IsProviderSuccess(string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
            return false;

        try
        {
            using var document = JsonDocument.Parse(responseBody);
            if (!document.RootElement.TryGetProperty("status", out var statusElement))
                return false;

            return statusElement.ValueKind == JsonValueKind.Number && statusElement.GetInt32() == 1;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string MaskMobile(string mobile)
    {
        var digits = new string(mobile.Where(char.IsDigit).ToArray());
        if (digits.Length < 4)
            return "****";

        return new string('*', Math.Max(0, digits.Length - 4)) + digits[^4..];
    }

    private sealed class SmsIrVerifyRequest
    {
        [JsonPropertyName("mobile")]
        public string Mobile { get; set; } = string.Empty;

        [JsonPropertyName("templateId")]
        public int TemplateId { get; set; }

        [JsonPropertyName("parameters")]
        public List<SmsIrVerifyParameter> Parameters { get; set; } = [];
    }

    private sealed class SmsIrVerifyParameter
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("value")]
        public string Value { get; set; } = string.Empty;
    }
}
