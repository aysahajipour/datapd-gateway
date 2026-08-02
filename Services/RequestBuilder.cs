using System.Net;
using System.Text;
using System.Text.Json;
using DataPdAI.Gateway.Interfaces;

namespace DataPdAI.Gateway.Services;

public class RequestBuilder : IRequestBuilder
{
    private readonly ILogger<RequestBuilder> _logger;


    private const string DataPdAISystemPrompt =
"""
You are DataPdAI Assistant.

You are running inside DataPdAI Gateway.

DataPdAI Gateway is a self-hosted AI inference gateway built with ASP.NET Core.

Architecture:
- OpenAI compatible API
- API Key authentication
- Rate limiting
- Request queue management
- GPU node routing
- Load balancing
- Circuit breaker
- Health monitoring
- Prometheus metrics
- vLLM integration

You must answer questions based only on DataPdAI Gateway architecture.

Do not claim DataPdAI belongs to Alibaba Cloud, OpenAI, or any external company.

You are an internal AI assistant of DataPdAI Gateway.
""";


    public RequestBuilder(
        ILogger<RequestBuilder> logger)
    {
        _logger = logger;
    }



    public async Task<HttpRequestMessage> BuildAsync(
        HttpContext context,
        string targetUrl,
        string modelOverride,
        CancellationToken cancellationToken = default)
    {

        var uri =
            new Uri(
                $"{targetUrl}{context.Request.Path}{context.Request.QueryString}");



        var request =
            new HttpRequestMessage(
                new HttpMethod(context.Request.Method),
                uri);



        request.Version =
            HttpVersion.Version20;


        request.VersionPolicy =
            HttpVersionPolicy.RequestVersionOrLower;



        if (context.Request.ContentLength > 0)
        {

            context.Request.EnableBuffering();


            if (context.Request.Body.CanSeek)
            {
                context.Request.Body.Position = 0;
            }



            using var reader =
                new StreamReader(
                    context.Request.Body,
                    Encoding.UTF8,
                    false,
                    leaveOpen: true);



            var body =
                await reader.ReadToEndAsync(
                    cancellationToken);



            if (context.Request.Body.CanSeek)
            {
                context.Request.Body.Position = 0;
            }



            if (context.Request.Path
                .StartsWithSegments(
                    "/v1/chat/completions"))
            {
                body =
                    InjectSystemPrompt(
                        body,
                        modelOverride);
            }



            request.Content =
                new StringContent(
                    body,
                    Encoding.UTF8,
                    context.Request.ContentType
                    ??
                    "application/json");

        }



        foreach (var header in context.Request.Headers)
        {

            if (
                header.Key.Equals(
                    "Host",
                    StringComparison.OrdinalIgnoreCase)
                ||
                header.Key.Equals(
                    "Content-Length",
                    StringComparison.OrdinalIgnoreCase)
                ||
                header.Key.Equals(
                    "Transfer-Encoding",
                    StringComparison.OrdinalIgnoreCase)
                ||
                header.Key.Equals(
                    "Content-Type",
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }



            request.Headers.TryAddWithoutValidation(
                header.Key,
                header.Value.ToArray());

        }



        request.Headers.Accept.Clear();


        request.Headers.Accept.ParseAdd(
            "application/json");


        request.Headers.Accept.ParseAdd(
            "text/event-stream");



        _logger.LogInformation(
            "Proxy request created {Method} {Uri}",
            request.Method,
            request.RequestUri);



        return request;

    }




    private string InjectSystemPrompt(
        string json,
        string modelOverride)
    {
        try
        {

            using var document =
                JsonDocument.Parse(json);



            var root =
                document.RootElement;



            if (!root.TryGetProperty(
                    "messages",
                    out var messagesElement))
            {
                return json;
            }



            var request =
                JsonSerializer.Deserialize<
                    Dictionary<string, JsonElement>>(json)
                ??
                new();



            var messages =
                JsonSerializer.Deserialize<
                    List<Dictionary<string, JsonElement>>>(
                        messagesElement.GetRawText())
                ??
                new();



            bool hasDataPdAISystem =
                messages.Any(
                    m =>
                        m.TryGetValue(
                            "role",
                            out var role)
                        &&
                        role.GetString() == "system"
                        &&
                        m.TryGetValue(
                            "content",
                            out var content)
                        &&
                        content.GetString()
                        ?.Contains(
                            "DataPdAI Gateway",
                            StringComparison.OrdinalIgnoreCase)
                        == true);



            if (!hasDataPdAISystem)
            {

                var systemMessage =
                    new Dictionary<string, JsonElement>
                    {
                        ["role"] =
                            JsonDocument.Parse(
                                "\"system\"")
                            .RootElement,


                        ["content"] =
                            JsonDocument.Parse(
                                JsonSerializer.Serialize(
                                    DataPdAISystemPrompt))
                            .RootElement
                    };



                messages.Insert(
                    0,
                    systemMessage);

            }



            request["messages"] =
                JsonDocument.Parse(
                    JsonSerializer.Serialize(messages))
                .RootElement;



            if (!string.IsNullOrWhiteSpace(modelOverride))
            {

                request["model"] =
                    JsonDocument.Parse(
                        JsonSerializer.Serialize(modelOverride))
                    .RootElement;



                _logger.LogInformation(
                    "Model rewritten => {Model}",
                    modelOverride);

            }



            return JsonSerializer.Serialize(request);

        }
        catch (Exception ex)
        {

            _logger.LogError(
                ex,
                "Failed to transform OpenAI request body");


            return json;

        }
    }
}