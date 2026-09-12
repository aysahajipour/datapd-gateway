using System.Text;
using DataPdAI.Gateway.Streaming;
namespace DataPdAI.Gateway.Tests;
public sealed class StreamLifetimeContentTests
{
    [Fact]
    public async Task ReadingDoesNotReleaseCapacity_DisposalReleasesExactlyOnce()
    {
        var released = 0;
        var content = new StreamLifetimeContent(new StringContent("سلام", Encoding.UTF8, "text/event-stream"), () => released++);
        using var stream = await content.ReadAsStreamAsync();
        using var reader = new StreamReader(stream);
        Assert.Equal("سلام", await reader.ReadToEndAsync());
        Assert.Equal(0, released);
        content.Dispose(); content.Dispose();
        Assert.Equal(1, released);
    }
}
