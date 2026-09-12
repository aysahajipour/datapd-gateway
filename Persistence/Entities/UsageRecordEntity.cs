namespace DataPdAI.Gateway.Persistence.Entities;

public sealed class UsageRecordEntity
{
    public Guid Id { get; set; }


    // ================================
    // Request Time
    // ================================

    public DateTime Timestamp { get; set; }
        = DateTime.UtcNow;



    // ================================
    // Client Information
    // ================================

    public Guid? ApiKeyId { get; set; }


    public ApiKeyEntity? ApiKey { get; set; }


    public string ClientName { get; set; }
        = string.Empty;



    // ================================
    // Model Routing
    // ================================

    public string Model { get; set; }
        = string.Empty;


    public string Node { get; set; }
        = string.Empty;


    public string Endpoint { get; set; }
        = string.Empty;



    // ================================
    // Token Usage
    // ================================

    public int PromptTokens { get; set; }


    public int CompletionTokens { get; set; }


    public int TotalTokens { get; set; }



    // ================================
    // Performance Metrics
    // ================================

    public double LatencyMs { get; set; }


    public int StatusCode { get; set; }


    public bool IsStreaming { get; set; }



    // ================================
    // Trace Information
    // ================================

    public string RequestId { get; set; }
        = string.Empty;


    public string ErrorMessage { get; set; }
        = string.Empty;
}
