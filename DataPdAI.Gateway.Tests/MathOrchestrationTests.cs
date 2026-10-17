using System.Net;
using System.Text;
using System.Text.Json;
using System.Security.Cryptography;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using DataPdAI.Gateway.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
namespace DataPdAI.Gateway.Tests;
public class MathOrchestrationTests
{
    const string Key="synthetic-math-trace-test-key-0123456789";
    [Theory][InlineData(false,2)][InlineData(true,2)][InlineData(false,4)][InlineData(true,4)]
    public async Task DependentStepsCarryResultsAndSignedTrace(bool stream,int count) {
        var (result,gateway,math)=await Run(stream,calls:count);
        using(result) {
            Assert.Equal(count+2,gateway.Bodies.Count);Assert.Equal(count,math.Count);
            Assert.Contains("3/10",gateway.Bodies[1]);
            var data=await result.Content.ReadAsStringAsync();
            if(stream) data=data.Split('\n')[0][6..];
            using var json=JsonDocument.Parse(data);
            var token=json.RootElement.GetProperty("math_trace").GetString()!;var parts=token.Split('.');
            Assert.Equal(HMACSHA256.HashData(Encoding.UTF8.GetBytes(Key),Encoding.UTF8.GetBytes("vitmeet.math.v1."+parts[0])),Convert.FromBase64String(parts[1]));
            using var trace=JsonDocument.Parse(Convert.FromBase64String(parts[0]));
            Assert.Equal(count,trace.RootElement.GetProperty("steps").GetArrayLength());
            Assert.Equal("complete",trace.RootElement.GetProperty("stopReason").GetString());
        }
    }
    [Theory]
    [InlineData(true,99,"exact",1,"repeated_call")]
    [InlineData(false,99,"exact",4,"step_limit")]
    [InlineData(false,99,"timeout",1,"tool_stopped")]
    [InlineData(false,99,"unsupported",1,"tool_stopped")]
    public async Task StopsSafely(bool repeat,int calls,string status,int steps,string reason) {
        var(result,gateway,math)=await Run(false,repeat,calls,status);
        using(result) {
            Assert.Equal(steps,math.Count);
            using var last=JsonDocument.Parse(gateway.Bodies.Last());Assert.False(last.RootElement.TryGetProperty("tools",out _));
            using var response=JsonDocument.Parse(await result.Content.ReadAsStringAsync());
            using var trace=JsonDocument.Parse(Convert.FromBase64String(response.RootElement.GetProperty("math_trace").GetString()!.Split('.')[0]));
            Assert.Equal(reason,trace.RootElement.GetProperty("stopReason").GetString());
        }
    }
    [Fact] public async Task CancellationStopsWork() {
        using var cts=new CancellationTokenSource();cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>Run(false,ct:cts.Token));
    }
    static async Task<(HttpResponseMessage,FakeGateway,Calculation)> Run(bool stream,bool repeat=false,int calls=2,string status="exact",CancellationToken ct=default) {
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"Math:Enabled","true"},{"Jwt:Key",Key}}).Build();
        var math=new Calculation(status);
        using var services=new ServiceCollection().AddSingleton<IConfiguration>(config).AddSingleton(new MathToolBridge(new HttpClient(math),config)).BuildServiceProvider();
        var gateway=new FakeGateway(repeat,calls);
        var orchestrator=new WebSearchOrchestrator(gateway,services,Options.Create(new WebSearchOptions()),NullLogger<WebSearchOrchestrator>.Instance);
        var request=new OpenAIChatRequest {Stream=stream,Messages=new(){new(){Role="user",Content="Calculate then double the result"}}};
        return(await orchestrator.ExecuteAsync(request,new DefaultHttpContext(),ct),gateway,math);
    }
    class Calculation(string status):HttpMessageHandler {
        public int Count;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct) {
            ct.ThrowIfCancellationRequested();Count++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new {status,result=new {text="3/10"}}))});
        }
    }
    class FakeGateway(bool repeat,int calls):IGatewayService {
        public List<string> Bodies {get;}=new();
        public async Task<HttpResponseMessage> ForwardAsync(HttpContext context,CancellationToken ct=default) {
            ct.ThrowIfCancellationRequested();Bodies.Add(await new StreamReader(context.Request.Body,leaveOpen:true).ReadToEndAsync(ct));
            using var request=JsonDocument.Parse(Bodies.Last());
            var useTool=request.RootElement.TryGetProperty("tools",out var tools);
            var planner=useTool && tools[0].GetProperty("function").GetProperty("name").GetString()=="math_next_step";
            var arguments=new Dictionary<string,object>();
            arguments["operation"]=planner && Bodies.Count>calls?"finish":"calculate";
            arguments["expression"]=repeat||Bodies.Count==1?"0.1+0.2":"3/10*"+Bodies.Count;
            object message=useTool?new {tool_calls=new[]{new {id="math"+Bodies.Count,type="function",function=new {name=planner?"math_next_step":"calculate_math",arguments=JsonSerializer.Serialize(arguments)}}}}:new {content="Done"};
            var body=JsonSerializer.Serialize(new {choices=new[]{new {message}}});
            var stream=request.RootElement.GetProperty("stream").GetBoolean();
            return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(stream?"data: "+body+"\n\ndata: [DONE]\n\n":body,Encoding.UTF8,stream?"text/event-stream":"application/json")};
        }
    }
}
