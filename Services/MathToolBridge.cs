using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

/// <summary>Only structured math data crosses the private service boundary; never generated code.</summary>
public sealed class MathToolBridge(HttpClient http, IConfiguration configuration)
{
    public bool Enabled => configuration.GetValue<bool>("Math:Enabled");
    public const string Name = "calculate_math";
    public const string Instructions = "For arithmetic, algebra, calculus, matrix or statistics calculations use calculate_math instead of mental calculation or web search. For multi-part problems, call one operation at a time, read its result, then call the next needed operation. Up to four calls are allowed. Do not repeat an identical call; reuse previous exact results. Complete every requested part before giving the final explanation, or explicitly say which part remains. " +
        "Translate the user's problem faithfully into the supported structured operation; do not invent missing data. Variables are real and angles radians. " +
        "Use explicit multiplication, e.g. 2*x; sqrt, sin, cos, tan, exp, log, Abs, pi and E are supported. Never pass Python code. " +
        "For a calculation not supported by the tool, explain the limitation or ask for missing information. " +
        "When the tool returns a result, preserve its exact value, domain restrictions and verification status. Explain useful mathematical steps in the conversation language. " +
        "Do not claim that your explanation was independently verified. For timeout, unsupported or error, state that calculation was not verified; never invent a successful tool result. " +
        "For statistics report population and sample variance separately. For indefinite integration include C. Use \\( ... \\) or \\[ ... \\] for formulas.";

    public JsonElement WithMathTool(JsonElement existing)
    {
        var tools=existing.EnumerateArray().Select(x=>x.Clone()).ToList();
        tools.Add(JsonSerializer.SerializeToElement(new {
            type="function", function=new {
                name=Name, description="Compute exact mathematics on the local server. One operation per request. Use for calculations instead of estimating. All expression and data values must be strings; variables real, angles radians.",
                parameters=new {
                    type="object", properties=new Dictionary<string,object> {
                        ["operation"]=new {type="string", @enum=new[]{"calculate","simplify","expand","factor","solve","differentiate","integrate","limit","matrix_determinant","matrix_inverse","statistics"}},
                        ["expression"]=new {type="string",description="Expression, or equation for solve. Examples: 0.1+0.2; (x^2-1)/(x-1)=2; exp(x^2)."},
                        ["variable"]=new {type="string",@enum=new[]{"x","y","z","t","a","b","c","n"}},
                        ["order"]=new {type="integer",minimum=1,maximum=5},
                        ["lower"]=new {type="string"},["upper"]=new {type="string"},["point"]=new {type="string"},
                        ["direction"]=new {type="string",@enum=new[]{"both","+","-"}},
                        ["values"]=new {type="array",items=new {type="string"},maxItems=100,description="statistics observations, e.g. [\"1\",\"2\",\"3\"]"},
                        ["matrix"]=new {type="array",items=new {type="array",items=new {type="string"}},maxItems=6}
                    }, required=new[]{"operation"},additionalProperties=false
                }
            }
        }));
        return JsonSerializer.SerializeToElement(tools);
    }

    public sealed record Call(string Id, string Arguments);
    public static string CanonicalArguments(string arguments)
    {
        try {
            using var json=JsonDocument.Parse(arguments);
            return JsonSerializer.Serialize(json.RootElement.EnumerateObject().OrderBy(p=>p.Name,StringComparer.Ordinal).ToDictionary(p=>p.Name,p=>p.Value));
        } catch(Exception e) when(e is JsonException or InvalidOperationException) {return arguments.Trim();}
    }
    public JsonElement ContinuationTool()
    {
        var tool=JsonNode.Parse(WithMathTool(JsonSerializer.SerializeToElement(Array.Empty<object>()))[0].GetRawText())!;
        tool["function"]!["name"]="math_next_step";
        tool["function"]!["description"]="Decide the next calculation needed to fulfill the entire user request. Use the actual operation and inputs for an unfinished calculation; use operation finish with empty expression only when all requested calculations already have tool results or cannot be performed. Never promise a calculation instead of requesting it.";
        var schema=tool["function"]!["parameters"]!;
        schema["properties"]!["operation"]!["enum"]!.AsArray().Add("finish");
        schema["required"]=JsonSerializer.SerializeToNode(new[]{"operation","expression"});
        return JsonSerializer.SerializeToElement(new[]{tool});
    }

    public static Call? Parse(string body,string name=Name)
    {
        try {
            using var doc=JsonDocument.Parse(body);
            var message=doc.RootElement.GetProperty("choices")[0].GetProperty("message");
            if(message.TryGetProperty("tool_calls",out var calls) && calls.ValueKind==JsonValueKind.Array) {
                foreach(var call in calls.EnumerateArray()) {
                    var fn=call.GetProperty("function");
                    if(fn.GetProperty("name").GetString()==name)
                        return new Call(call.TryGetProperty("id",out var id)?id.GetString()??"math_call":"math_call",fn.GetProperty("arguments").GetString()??"{}");
                }
            }
            if(message.TryGetProperty("content",out var content) && content.ValueKind==JsonValueKind.String) {
                var text=content.GetString()??"";var start=text.IndexOf("<tool_call>",StringComparison.Ordinal);var end=text.IndexOf("</tool_call>",StringComparison.Ordinal);
                if(start>=0 && end>start) {
                    using var embedded=JsonDocument.Parse(text[(start+11)..end]);
                    var root=embedded.RootElement;
                    if(root.GetProperty("name").GetString()==name) {
                        var args=root.GetProperty("arguments");
                        return new Call("math_"+Guid.NewGuid().ToString("N"),args.ValueKind==JsonValueKind.String?args.GetString()??"{}":args.GetRawText());
                    }
                }
            }
        } catch(Exception e) when(e is JsonException or InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException) { }
        return null;
    }

    public async Task<string> Calculate(Call call,CancellationToken ct)
    {
        if(call.Arguments.Length>16384) return "{\"status\":\"needs_clarification\",\"code\":\"input_limit\"}";
        try {
            using var json=JsonDocument.Parse(call.Arguments);
            if(json.RootElement.ValueKind!=JsonValueKind.Object) return "{\"status\":\"needs_clarification\",\"code\":\"object_required\"}";
            using var request=new HttpRequestMessage(HttpMethod.Post,(configuration["Math:Url"]??"http://vitmeet-math:8080")+"/calculate") {Content=new StringContent(call.Arguments,Encoding.UTF8,"application/json")};
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(10));
            using var response=await http.SendAsync(request,timeout.Token);
            if(!response.IsSuccessStatusCode) return "{\"status\":\"unavailable\"}";
            var result=await response.Content.ReadAsStringAsync(timeout.Token);
            if(result.Length>24000) return "{\"status\":\"unsupported\",\"code\":\"output_limit\"}";
            using var parsed=JsonDocument.Parse(result);
            return parsed.RootElement.GetRawText();
        } catch(OperationCanceledException) when(!ct.IsCancellationRequested) { return "{\"status\":\"timeout\"}"; }
        catch(Exception e) when(e is HttpRequestException or JsonException) {return "{\"status\":\"unavailable\"}";}
    }

    public static void AppendResult(OpenAIChatRequest request,Call call,string result)
    {
        var userText=request.Messages.LastOrDefault(m=>m.Role=="user")?.Content??"";
        request.Messages.Add(new OpenAIChatMessage {Role="assistant",Content=null,ExtensionData=new() {
            ["tool_calls"]=JsonSerializer.SerializeToElement(new[]{new {id=call.Id,type="function",function=new {name=Name,arguments=call.Arguments}}})
        }});
        request.Messages.Add(new OpenAIChatMessage {Role="tool",Content=result,ExtensionData=new() { ["tool_call_id"]=JsonSerializer.SerializeToElement(call.Id)}});
        // The BFF adds this bounded language marker after resolving conversation overrides.
        // Reassert it after English tool data so the explanation keeps the conversation language.
        var directives=new Dictionary<string,string> {
            ["Persian"]="پاسخ و توضیح را فقط به فارسی بنویس.",
            ["English"]="Write the answer and explanation only in English.",
            ["Arabic"]="اكتب الإجابة والشرح باللغة العربية فقط، ولا تستخدم كلمات من لغات أخرى.",
            ["French"]="Rédige la réponse et les explications uniquement en français.",
            ["Korean"]="답변과 설명은 한국어로만 작성하세요.",
            ["Spanish"]="Escribe la respuesta y la explicación únicamente en español.",
            ["Chinese"]="请只用中文回答和解释。"
        };
        var marker=userText.LastIndexOf("[Response language: ",StringComparison.Ordinal);
        if(marker>=0) foreach(var entry in directives)
            if(userText.AsSpan(marker).StartsWith("[Response language: "+entry.Key+"]",StringComparison.Ordinal)) {
                request.Messages.Add(new OpenAIChatMessage {Role="system",Content=entry.Value+" Preserve mathematical notation and exact tool results."});break;
            }
    }
}
