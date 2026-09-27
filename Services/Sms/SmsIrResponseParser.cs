using System.Text.Json;

namespace DataPdAI.Gateway.Services.Sms;

public sealed class SmsIrResponseParser
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public SmsIrParseResult Parse(HttpResponseMessage response, string responseBody)
    {
        if (!response.IsSuccessStatusCode)
        {
            return new SmsIrParseResult
            {
                Success = false,
                HttpStatusCode = (int)response.StatusCode,
                ProviderMessage = SanitizeMessage(responseBody)
            };
        }

        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return new SmsIrParseResult
            {
                Success = false,
                HttpStatusCode = (int)response.StatusCode
            };
        }

        SmsIrApiResponse? payload;
        try
        {
            payload = JsonSerializer.Deserialize<SmsIrApiResponse>(responseBody, JsonOptions);
        }
        catch (JsonException)
        {
            return new SmsIrParseResult
            {
                Success = false,
                HttpStatusCode = (int)response.StatusCode,
                ProviderMessage = "Unparseable provider response."
            };
        }

        if (payload is null)
        {
            return new SmsIrParseResult
            {
                Success = false,
                HttpStatusCode = (int)response.StatusCode
            };
        }

        return new SmsIrParseResult
        {
            Success = payload.Status == 1,
            HttpStatusCode = (int)response.StatusCode,
            ProviderStatus = payload.Status,
            MessageId = payload.Data?.MessageId,
            ProviderMessage = SanitizeMessage(payload.Message)
        };
    }

    public static string? SanitizeMessage(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var trimmed = raw.Trim();
        if (trimmed.Length > 200)
            trimmed = trimmed[..200];

        // Never echo API keys or long secrets that providers sometimes include.
        if (trimmed.Contains("api", StringComparison.OrdinalIgnoreCase) &&
            trimmed.Contains("key", StringComparison.OrdinalIgnoreCase))
        {
            return "Provider rejected the request.";
        }

        return trimmed;
    }
}

public sealed class SmsIrParseResult
{
    public bool Success { get; init; }

    public int HttpStatusCode { get; init; }

    public int? ProviderStatus { get; init; }

    public long? MessageId { get; init; }

    public string? ProviderMessage { get; init; }
}
