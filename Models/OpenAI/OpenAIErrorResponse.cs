namespace DataPdAI.Gateway.Models.OpenAI;

public sealed class OpenAIErrorResponse
{
    public OpenAIError Error { get; set; } = new();
}


public sealed class OpenAIError
{
    public string Message { get; set; } = string.Empty;


    public string Type { get; set; } = string.Empty;


    public string? Param { get; set; }


    public string Code { get; set; } = string.Empty;


    public string? TraceId { get; set; }
}