namespace DataPdAI.Gateway.Models;


public class OpenAIErrorResponse
{
    public OpenAIError Error { get; set; } = new();
}



public class OpenAIError
{
    public string Message { get; set; } = string.Empty;


    public string Type { get; set; } = "gateway_error";


    public string? Code { get; set; }
}
