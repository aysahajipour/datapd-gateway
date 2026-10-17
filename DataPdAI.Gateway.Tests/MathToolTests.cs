using System.Net;
using System.Text;
using System.Text.Json;
using DataPdAI.Gateway.Models;
using DataPdAI.Gateway.Services;
using Microsoft.Extensions.Configuration;

namespace DataPdAI.Gateway.Tests;
public class MathToolTests
{
    [Fact]
    public async Task EducationUsesOnlyConfiguredInternalLibraryAndCanBeDisabled()
    {
        var handler=new EducationHandler();
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"Math:EducationEnabled","true"},{"Math:EducationUrl","http://library.internal:8080"}}).Build();
        var bridge=new MathToolBridge(new HttpClient(handler),config);
        var call=new MathToolBridge.Call("edu","{\"operation\":\"search_education\",\"expression\":\"chain rule\"}");
        Assert.Contains("found",await bridge.Calculate(call,CancellationToken.None));
        Assert.Equal("http://library.internal:8080/search",handler.Url);
        var disabled=new MathToolBridge(new HttpClient(handler),new ConfigurationBuilder().Build());
        Assert.Contains("education_disabled",await disabled.Calculate(call,CancellationToken.None));Assert.Equal(1,handler.Calls);
    }
    class EducationHandler:HttpMessageHandler {
        public string? Url;public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct) {
            Url=request.RequestUri!.ToString();Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("{\"status\":\"found\",\"sources\":[]}")});
        }
    }
    [Fact]
    public void ContinuationRequiresOperationAndExpressionAndSupportsFinishing()
    {
        var bridge=new MathToolBridge(new HttpClient(),new ConfigurationBuilder().Build());
        var tool=bridge.ContinuationTool()[0].GetProperty("function");
        Assert.Equal("math_next_step",tool.GetProperty("name").GetString());
        Assert.Equal(new[]{"operation","expression"},tool.GetProperty("parameters").GetProperty("required").EnumerateArray().Select(x=>x.GetString()));
        Assert.Contains("finish",tool.GetProperty("parameters").GetProperty("properties").GetProperty("operation").GetProperty("enum").EnumerateArray().Select(x=>x.GetString()));
        Assert.Equal(MathToolBridge.CanonicalArguments("{\"expression\":\"x\",\"operation\":\"calculate\"}"),MathToolBridge.CanonicalArguments("{ \"operation\": \"calculate\", \"expression\": \"x\" }"));
    }
    [Fact]
    public void FinalExplanationUsesLastBffLanguageMarkerAfterToolResult()
    {
        var request=new OpenAIChatRequest {Messages=new(){new(){Role="user",Content="[Response language: English] earlier text\n[Response language: Arabic]"}}};
        MathToolBridge.AppendResult(request,new("id","{}"),"{}");
        Assert.Equal("system",request.Messages[^1].Role);
        Assert.Contains("باللغة العربية فقط",request.Messages[^1].Content);
    }
    [Fact]
    public void ParsesNativeCallAndKeepsArgumentsAsData()
    {
        var body=JsonSerializer.Serialize(new {choices=new[]{new {message=new {tool_calls=new[]{new {id="test",function=new {name="calculate_math",arguments="{\"operation\":\"calculate\",\"expression\":\"0.1+0.2\"}"}}}}}}});
        var call=MathToolBridge.Parse(body);Assert.NotNull(call);Assert.Equal("test",call.Id);
        var request=new OpenAIChatRequest();MathToolBridge.AppendResult(request,call,"{\"status\":\"exact\"}");
        Assert.Equal(new[]{"assistant","tool"},request.Messages.Select(m=>m.Role));
        Assert.Equal("test",request.Messages[1].ExtensionData!["tool_call_id"].GetString());
    }
    [Fact]
    public void ParsesObservedQwenTextToolCall()
    {
        var body=JsonSerializer.Serialize(new {choices=new[]{new {message=new {content="<tool_call>{\"name\":\"calculate_math\",\"arguments\":{\"operation\":\"statistics\",\"values\":[\"1\",\"2\",\"3\"]}}</tool_call>"}}}});
        Assert.Contains("statistics",MathToolBridge.Parse(body)!.Arguments);
    }
    [Theory]
    [InlineData("bad json")]
    [InlineData("{\"choices\":[]}")]
    [InlineData("{\"choices\":[{\"message\":{\"content\":\"hello\"}}]}")]
    public void NormalOrMalformedAnswersAreNotToolCalls(string body) => Assert.Null(MathToolBridge.Parse(body));
    [Fact]
    public async Task InternalFailureIsExplicitNotInventedMath()
    {
        var bridge=new MathToolBridge(new HttpClient(new Failure()),new ConfigurationBuilder().Build());
        Assert.False(bridge.Enabled);
        Assert.Equal("{\"status\":\"unavailable\"}",await bridge.Calculate(new("id","{}"),CancellationToken.None));
    }
    class Failure:HttpMessageHandler {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
    }
}
