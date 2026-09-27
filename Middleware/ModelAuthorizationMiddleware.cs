using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Middleware;

public sealed class ModelAuthorizationMiddleware
{
    private readonly RequestDelegate _next;

    private readonly ILogger<ModelAuthorizationMiddleware> _logger;


    public ModelAuthorizationMiddleware(
        RequestDelegate next,
        ILogger<ModelAuthorizationMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }



    public async Task InvokeAsync(
        HttpContext context)
    {

        if (!context.Request.Path.StartsWithSegments(
            "/v1/chat/completions"))
        {
            await _next(context);
            return;
        }



        if (!context.Items.TryGetValue(
            "ApiClient",
            out var clientObj))
        {
            await _next(context);
            return;
        }



        var client = clientObj as ApiKey;


        if (client == null)
        {
            await _next(context);
            return;
        }



        context.Request.EnableBuffering();


        using var reader =
            new StreamReader(
                context.Request.Body,
                leaveOpen: true);


        var body =
            await reader.ReadToEndAsync();


        context.Request.Body.Position = 0;



        using var json =
            System.Text.Json.JsonDocument.Parse(body);


        if (!json.RootElement.TryGetProperty(
            "model",
            out var modelElement))
        {
            await _next(context);
            return;
        }



        var requestedModel =
            modelElement.GetString();



        if (string.IsNullOrWhiteSpace(requestedModel) ||
            !client.AllowedModels.Contains(requestedModel))
        {

            _logger.LogWarning(
                "Model access denied. Client={Client} Model={Model}",
                client.Name,
                requestedModel);



            context.Response.StatusCode =
                StatusCodes.Status403Forbidden;


            await context.Response.WriteAsJsonAsync(
                new
                {
                    error = new
                    {
                        message =
                        "Model access denied",

                        type =
                        "authorization_error",

                        code =
                        "model_not_allowed"
                    }
                });


            return;
        }



        await _next(context);

    }
}