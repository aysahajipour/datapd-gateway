namespace DataPdAI.Gateway.Models;

public sealed class UsageRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();


    // ================================
    // Request Time
    // ================================

    public DateTime Timestamp { get; init; }
        = DateTime.UtcNow;



    // ================================
    // Client Information
    // ================================

    public string ApiKey { get; init; }
        = string.Empty;


    public string ClientName { get; init; }
        = string.Empty;



    // ================================
    // Model Routing
    // ================================

    public string Model { get; init; }
        = string.Empty;


    public string Endpoint { get; init; }
        = string.Empty;


    public string Node { get; init; }
        = string.Empty;



    // ================================
    // Token Usage
    // ================================

    public int PromptTokens { get; init; }


    public int CompletionTokens { get; init; }


    public int TotalTokens { get; init; }



    // ================================
    // Performance Metrics
    // ================================

    public double LatencyMs { get; init; }


    public int StatusCode { get; init; }


    public bool IsStreaming { get; init; }



    // ================================
    // Trace Information
    // ================================

    public string RequestId { get; init; }
        = string.Empty;


    public string ErrorMessage { get; init; }
        = string.Empty;
}
