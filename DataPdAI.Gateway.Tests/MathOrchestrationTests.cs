using System.Net;
using System.Text;
using System.Text.Json;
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
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MathUsesStructuredToolThenFinalPassAndRestoresStreaming(bool stream)
    {
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"Math:Enabled","true"}}).Build();
        var services=new ServiceCollection().AddSingleton(new MathToolBridge(new HttpClient(new Calculation()),config)).BuildServiceProvider();
        var gateway=new FakeGateway();
        var orchestrator=new WebSearchOrchestrator(gateway,services,Options.Create(new WebSearchOptions()),NullLogger<WebSearchOrchestrator>.Instance);
        var context=new DefaultHttpContext();
        var request=new OpenAIChatRequest {Stream=stream,Messages=new(){new(){Role="user",Content="Calculate 0.1+0.2"}}};
        using var result=await orchestrator.ExecuteAsync(request,context,CancellationToken.None);
        Assert.Equal(2,gateway.Bodies.Count);
        Assert.Contains("calculate_math",gateway.Bodies[0]);
        using var final=JsonDocument.Parse(gateway.Bodies[1]);
        Assert.Equal(stream,final.RootElement.GetProperty("stream").GetBoolean());
        Assert.False(final.RootElement.TryGetProperty("tools",out _));
        Assert.Contains("3/10",gateway.Bodies[1]);Assert.Equal("exact",result.Headers.GetValues("X-Math-Status").Single());
    }
    class Calculation:HttpMessageHandler {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("{\"status\":\"exact\",\"result\":{\"text\":\"3/10\"}}")});
    }
    class FakeGateway:IGatewayService {
        public List<string> Bodies {get;}=new();
        public async Task<HttpResponseMessage> ForwardAsync(HttpContext context,CancellationToken ct=default) {
            Bodies.Add(await new StreamReader(context.Request.Body,leaveOpen:true).ReadToEndAsync(ct));
            var body=Bodies.Count==1?"{\"choices\":[{\"message\":{\"tool_calls\":[{\"id\":\"math1\",\"function\":{\"name\":\"calculate_math\",\"arguments\":\"{\\\"operation\\\":\\\"calculate\\\",\\\"expression\\\":\\\"0.1+0.2\\\"}\"}}]}}]}":"{\"choices\":[{\"message\":{\"content\":\"3/10\"}}]}";
            return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(body,Encoding.UTF8,"application/json")};
        }
    }
}
