namespace DataPdAI.Gateway.Configuration;

public sealed class WebSearchOptions
{
    public const string SectionName = "WebSearch";

    public string BaseUrl { get; set; } = "http://searxng-core:8080";

    public int TimeoutSeconds { get; set; } = 20;

    public int MaxResults { get; set; } = 5;
}
