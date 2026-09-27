using System.Text.Json;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Tests;

public sealed class OpenAIChatRequestTests
{
    [Fact]
    public void JsonExtensionData_RoundtripsUnknownFields()
    {
        const string json = """
            {
              "model": "test-model",
              "messages": [{ "role": "user", "content": "hi", "name": "alice" }],
              "stream": false,
              "temperature": 0.2,
              "logit_bias": { "50256": -100 },
              "user": "customer-1"
            }
            """;

        var request = JsonSerializer.Deserialize<OpenAIChatRequest>(json);
        Assert.NotNull(request);
        Assert.Equal("test-model", request!.Model);
        Assert.False(request.Stream);
        Assert.Equal(0.2, request.Temperature);
        Assert.NotNull(request.ExtensionData);
        Assert.True(request.ExtensionData!.ContainsKey("logit_bias"));
        Assert.True(request.ExtensionData.ContainsKey("user"));

        Assert.Single(request.Messages);
        Assert.NotNull(request.Messages[0].ExtensionData);
        Assert.True(request.Messages[0].ExtensionData!.ContainsKey("name"));

        var roundtrip = JsonSerializer.Serialize(request);
        using var doc = JsonDocument.Parse(roundtrip);
        var root = doc.RootElement;

        Assert.Equal("test-model", root.GetProperty("model").GetString());
        Assert.True(root.TryGetProperty("logit_bias", out _));
        Assert.Equal("customer-1", root.GetProperty("user").GetString());
        Assert.Equal("alice", root.GetProperty("messages")[0].GetProperty("name").GetString());
    }

    [Fact]
    public void MaxCompletionTokens_IsPreserved()
    {
        const string json = """
            {
              "model": "test-model",
              "messages": [{ "role": "user", "content": "hi" }],
              "max_completion_tokens": 128
            }
            """;

        var request = JsonSerializer.Deserialize<OpenAIChatRequest>(json);
        Assert.Equal(128, request!.MaxCompletionTokens);
    }
}
