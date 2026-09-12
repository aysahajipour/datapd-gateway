using System.Text.Json;
using DataPdAI.Gateway.Models;
using Xunit;
namespace DataPdAI.Gateway.Tests;
public class StreamOptionsTests {
 [Fact] public void UsageRequestSurvivesGatewayBodyRebuild() {
  var request=JsonSerializer.Deserialize<OpenAIChatRequest>("""{"model":"m","stream":true,"stream_options":{"include_usage":true}}""")!;
  using var forwarded=JsonDocument.Parse(JsonSerializer.Serialize(request));
  Assert.True(forwarded.RootElement.GetProperty("stream_options").GetProperty("include_usage").GetBoolean());
 }
}
