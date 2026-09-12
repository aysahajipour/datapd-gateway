using System.Text.Json.Serialization;

namespace DataPdAI.Gateway.Models;

public sealed class WebSearchRequest
{
    [JsonPropertyName("query")]
    public string Query { get; set; } = string.Empty;

    [JsonPropertyName("max_results")]
    public int? MaxResults { get; set; }

    [JsonPropertyName("intent")]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public WebSearchIntent Intent { get; set; } = WebSearchIntent.General;
}
