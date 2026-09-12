using System.Text;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using DataPdAI.Gateway.Services;
using DataPdAI.Gateway.Streaming;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
namespace DataPdAI.Gateway.Tests;
public class SseTerminalTests {
 sealed class Queue : IUsageQueue {
  public int Count; public void Enqueue(UsageRecord record)=>Count++;
  public Task<UsageRecord> DequeueAsync(CancellationToken ct)=>throw new NotSupportedException();
 }
 [Theory] [InlineData(true)] [InlineData(false)]
 public async Task OnlyValidTerminalRecordsCompletedStream(bool done) {
  var metrics=new StreamMetrics();var queue=new Queue();var context=new DefaultHttpContext();var accepted=false;
  context.Items[GatewayStreamForwardState.ItemKey]=new GatewayStreamForwardState {OnCompleted=()=>accepted=true};
  var sut=new SseStreamProcessor(NullLogger<SseStreamProcessor>.Instance,metrics,new StreamUsageExtractor(),queue,new HttpContextAccessor {HttpContext=context});
  using var source=new MemoryStream(Encoding.UTF8.GetBytes("data: {\"choices\":[{\"delta\":{\"content\":\"سلام\"}}]}\n\n"+(done?"data: [DONE]\n\n":"")));
  using var output=new MemoryStream();
  if(done)await sut.ProcessAsync(source,output,CancellationToken.None);
  else await Assert.ThrowsAsync<EndOfStreamException>(()=>sut.ProcessAsync(source,output,CancellationToken.None));
  Assert.Equal(done,accepted);Assert.Equal(done?1:0,metrics.CompletedStreams);Assert.Equal(0,metrics.ActiveStreams);Assert.Equal(done?1:0,queue.Count);
  Assert.Contains("سلام",Encoding.UTF8.GetString(output.ToArray()));
 }
}
