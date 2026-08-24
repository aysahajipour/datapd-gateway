using DataPdAI.Gateway.Services;

namespace DataPdAI.Gateway.Tests;

public sealed class StreamUsageExtractorTests
{
    private readonly StreamUsageExtractor _sut = new();

    [Fact]
    public void TryParseChunk_ReadsUsageFromSseDataLine()
    {
        var usage = _sut.TryParseChunk(
            """data: {"usage":{"prompt_tokens":4,"completion_tokens":6,"total_tokens":10}}""");

        Assert.NotNull(usage);
        Assert.Equal(4, usage!.PromptTokens);
        Assert.Equal(6, usage.CompletionTokens);
        Assert.Equal(10, usage.TotalTokens);
    }

    [Fact]
    public void TryParseChunk_IgnoresDeltasAndDone()
    {
        Assert.Null(_sut.TryParseChunk("""data: {"choices":[{"delta":{"content":"Hi"}}]}"""));
        Assert.Null(_sut.TryParseChunk("data: [DONE]"));
        Assert.Null(_sut.TryParseChunk(string.Empty));
    }
}
