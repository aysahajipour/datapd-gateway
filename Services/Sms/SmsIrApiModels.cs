using System.Text.Json.Serialization;

namespace DataPdAI.Gateway.Services.Sms;

internal sealed class SmsIrVerifyRequest
{
    [JsonPropertyName("mobile")]
    public string Mobile { get; set; } = string.Empty;

    [JsonPropertyName("templateId")]
    public int TemplateId { get; set; }

    [JsonPropertyName("parameters")]
    public List<SmsIrVerifyParameter> Parameters { get; set; } = [];
}

internal sealed class SmsIrVerifyParameter
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("value")]
    public string Value { get; set; } = string.Empty;
}

internal sealed class SmsIrApiResponse
{
    [JsonPropertyName("status")]
    public int Status { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("data")]
    public SmsIrVerifyData? Data { get; set; }
}

internal sealed class SmsIrVerifyData
{
    [JsonPropertyName("messageId")]
    public long MessageId { get; set; }

    [JsonPropertyName("cost")]
    public decimal Cost { get; set; }
}
