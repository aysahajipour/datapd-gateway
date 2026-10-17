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
public class MathEducationOrchestrationTests {
 [Theory][InlineData(false)][InlineData(true)]
 public async Task TranslatesLocallyRetrievesThenCalculatesAndSignsSources(bool stream) {
  var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"Math:Enabled","true"},{"Math:EducationEnabled","true"},{"Jwt:Key","synthetic-education-test-key-0123456789"}}).Build();
  var handler=new LibraryHandler();using var services=new ServiceCollection().AddSingleton<IConfiguration>(config).AddSingleton(new MathToolBridge(new HttpClient(handler),config)).BuildServiceProvider();
  var model=new Model();var orchestrator=new WebSearchOrchestrator(model,services,Options.Create(new WebSearchOptions()),NullLogger<WebSearchOrchestrator>.Instance);
  using var response=await orchestrator.ExecuteAsync(new OpenAIChatRequest {Stream=stream,Messages=new(){new(){Role="user",Content="Explain and differentiate x^2 [Response language: Persian]"}}},new DefaultHttpContext(),CancellationToken.None);
  Assert.Equal(5,model.Bodies.Count);Assert.DoesNotContain("Response language",model.Bodies[1]);Assert.Contains("Translate the mathematical",model.Bodies[1]);
  Assert.Contains("chain rule",handler.Inputs[0]);Assert.Contains("differentiate",handler.Inputs[1]);Assert.Contains("[M123]",model.Bodies.Last());
  var body=await response.Content.ReadAsStringAsync();if(stream)body=body.Split('\n')[0][6..];
  using var result=JsonDocument.Parse(body);using var trace=JsonDocument.Parse(Convert.FromBase64String(result.RootElement.GetProperty("math_trace").GetString()!.Split('.')[0]));
  var steps=trace.RootElement.GetProperty("steps");Assert.Equal(2,steps.GetArrayLength());Assert.Equal("M123",steps[0].GetProperty("output").GetProperty("sources")[0].GetProperty("id").GetString());
 }
 class LibraryHandler:HttpMessageHandler {
  public List<string> Inputs=new();
  protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){
   Inputs.Add(await req.Content!.ReadAsStringAsync(ct));
   object result=Inputs.Count==1?new {status="found",sources=new[]{new {id="M123",book="Book",section="Chain rule",excerpt="The chain rule differentiates a composition."}}}:new {status="exact",result=new {text="2*x"}};
   return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(result))};
  }
 }
 class Model:IGatewayService {
  public List<string> Bodies=new();
  public async Task<HttpResponseMessage> ForwardAsync(HttpContext context,CancellationToken ct=default){
   Bodies.Add(await new StreamReader(context.Request.Body,leaveOpen:true).ReadToEndAsync(ct));int n=Bodies.Count;
   string name=n<=2?"search_education":"math_next_step";
   string args=n switch {1=>"{\"expression\":\"قاعده زنجیره\"}",2=>"{\"expression\":\"chain rule\"}",3=>"{\"operation\":\"differentiate\",\"expression\":\"x^2\"}",_=>"{\"operation\":\"finish\",\"expression\":\"\"}"};
   object message=n<5?new {tool_calls=new[]{new {id="call"+n,function=new {name,arguments=args}}}}:new {content="Explanation [M123]"};
   var body=JsonSerializer.Serialize(new {choices=new[]{new {message}}});using var request=JsonDocument.Parse(Bodies.Last());bool stream=request.RootElement.GetProperty("stream").GetBoolean();
   return new(HttpStatusCode.OK){Content=new StringContent(stream?"data: "+body+"\n\ndata: [DONE]\n\n":body,Encoding.UTF8,stream?"text/event-stream":"application/json")};
  }
 }
}
