using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DataPdAI.Gateway.Services;

public static class MathTrace
{
    public const int MaxSteps = 4;
    public sealed record Step(int number, JsonElement input, JsonElement output, long milliseconds);
    public static string Sign(HttpContext context,IConfiguration config,List<Step> steps,string stopReason)
    {
        var key=config["Jwt:Key"]??throw new InvalidOperationException("Math trace signing key missing");
        var data=new {version=1,runId=Guid.NewGuid().ToString(),owner=context.User.FindFirstValue(ClaimTypes.NameIdentifier)??"",createdAt=DateTimeOffset.UtcNow,stopReason,steps};
        var payload=Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(data));
        var signature=Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(key),Encoding.UTF8.GetBytes("vitmeet.math.v1."+payload)));
        return payload+"."+signature;
    }
    public static async Task<HttpResponseMessage> Attach(HttpResponseMessage response,string token,CancellationToken ct)
    {
        if(!response.IsSuccessStatusCode) return response;
        if(response.Content.Headers.ContentType?.MediaType=="text/event-stream")
            response.Content=new TraceContent(response.Content,token);
        else {
            var old=response.Content;
            var node=JsonNode.Parse(await old.ReadAsStringAsync(ct))!.AsObject();node["math_trace"]=token;
            response.Content=new StringContent(node.ToJsonString(),Encoding.UTF8,"application/json");old.Dispose();
        }
        return response;
    }
    sealed class TraceContent : HttpContent
    {
        readonly HttpContent inner;readonly byte[] prefix;
        public TraceContent(HttpContent content,string token) {
            inner=content;prefix=Encoding.UTF8.GetBytes("data: "+JsonSerializer.Serialize(new {math_trace=token})+"\n\n");
            Headers.ContentType=new("text/event-stream");
        }
        protected override bool TryComputeLength(out long length){length=0;return false;}
        protected override Task SerializeToStreamAsync(Stream stream,TransportContext? context)=>SerializeToStreamAsync(stream,context,CancellationToken.None);
        protected override async Task SerializeToStreamAsync(Stream stream,TransportContext? context,CancellationToken ct) {
            await stream.WriteAsync(prefix,ct);await stream.FlushAsync(ct);await inner.CopyToAsync(stream,ct);
        }
        protected override void Dispose(bool disposing){if(disposing)inner.Dispose();base.Dispose(disposing);}
    }
}
