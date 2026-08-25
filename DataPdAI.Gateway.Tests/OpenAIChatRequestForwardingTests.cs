using System.Text.Json;
using System.Text.Json.Serialization;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Tests;

public sealed class OpenAIChatRequestForwardingTests
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    [Fact]
    public void Rebuild_ForwardsExtendedOpenAiFields()
    {
        var json = """
            {
              "model": "Qwen/Qwen3-4B-AWQ",
              "messages": [{"role":"user","content":"hi"}],
              "stream": false,
              "max_tokens": 64,
              "temperature": 0.2,
              "top_p": 0.9,
              "presence_penalty": 0.1,
              "frequency_penalty": 0.2,
              "seed": 42,
              "user": "datapdai-api",
              "stop": ["END"],
              "response_format": {"type":"json_object"},
              "chat_template_kwargs": {"enable_thinking": false}
            }
            """;

        var request = JsonSerializer.Deserialize<OpenAIChatRequest>(json, Options);
        Assert.NotNull(request);

        var rebuilt = JsonSerializer.Serialize(request, Options);
        using var doc = JsonDocument.Parse(rebuilt);
        var root = doc.RootElement;

        Assert.Equal("Qwen/Qwen3-4B-AWQ", root.GetProperty("model").GetString());
        Assert.Equal(0.9, root.GetProperty("top_p").GetDouble());
        Assert.Equal(42, root.GetProperty("seed").GetInt64());
        Assert.Equal("datapdai-api", root.GetProperty("user").GetString());
        Assert.Equal(JsonValueKind.Array, root.GetProperty("stop").ValueKind);
        Assert.Equal("json_object", root.GetProperty("response_format").GetProperty("type").GetString());
        Assert.False(root.TryGetProperty("tools", out _));
    }
}
