namespace DataPdAI.Gateway.Streaming;


public sealed class OpenAIStreamChunk
{

    public string Id { get; set; } =
        $"chatcmpl-{Guid.NewGuid()}";


    public string Object =>
        "chat.completion.chunk";


    public long Created =>
        DateTimeOffset.UtcNow.ToUnixTimeSeconds();


    public string Model { get; set; } = "";



    public List<StreamChoice> Choices { get; set; }
        = new();

}



public sealed class StreamChoice
{

    public int Index { get; set; }


    public StreamDelta Delta { get; set; }
        = new();


    public string? FinishReason { get; set; }

}



public sealed class StreamDelta
{

    public string Role { get; set; } = "assistant";


    public string? Content { get; set; }

}
