namespace DataPdAI.Gateway.Models;

public class OpenAIChatRequest
{
    public string? Model { get; set; }

    public bool Stream { get; set; }
}