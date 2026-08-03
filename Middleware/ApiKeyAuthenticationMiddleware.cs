using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Middleware;

public sealed class ApiKeyAuthenticationMiddleware
{
    private readonly RequestDelegate _next;

    private readonly ApiKeyOptions _options;

    private readonly ILogger<ApiKeyAuthenticationMiddleware> _logger;


    public ApiKeyAuthenticationMiddleware(
        RequestDelegate next,
        IOptions<ApiKeyOptions> options,
        ILogger<ApiKeyAuthenticationMiddleware> logger)
    {
        _next = next;

        _options = options.Value;

        _logger = logger;


        _logger.LogInformation(
            "API Key Authentication initialized. Enabled={Enabled}",
            _options.Enabled);
    }





    public async Task InvokeAsync(
        HttpContext context)
    {

        if (IsPublicEndpoint(context.Request.Path))
        {
            await _next(context);
            return;
        }



        if (!_options.Enabled)
        {
            await _next(context);
            return;
        }



        string? apiKey = null;



        // Authorization: Bearer xxx
        if (context.Request.Headers.TryGetValue(
                "Authorization",
                out var authorization))
        {

            var value =
                authorization.FirstOrDefault();


            if (!string.IsNullOrWhiteSpace(value) &&
                value.StartsWith(
                    "Bearer ",
                    StringComparison.OrdinalIgnoreCase))
            {

                apiKey =
                    value["Bearer ".Length..]
                    .Trim();

            }
        }





        // X-API-Key support
        if (string.IsNullOrWhiteSpace(apiKey) &&
            context.Request.Headers.TryGetValue(
                "X-API-Key",
                out var xApiKey))
        {
            apiKey =
                xApiKey.FirstOrDefault();
        }





        if (string.IsNullOrWhiteSpace(apiKey))
        {

            await Unauthorized(
                context,
                "Missing API Key");

            return;
        }





        var apiKeyStore =
            context.RequestServices
                .GetRequiredService<IApiKeyStore>();



        var client =
            await apiKeyStore.GetAsync(
                apiKey,
                context.RequestAborted);





        if (client == null)
        {

            _logger.LogWarning(
                "Invalid API Key attempt {Key}",
                MaskKey(apiKey));


            await Unauthorized(
                context,
                "Invalid API Key");

            return;
        }





        if (!client.Enabled)
        {

            await Unauthorized(
                context,
                "API Key disabled");

            return;
        }





        context.Items["ApiClient"] =
            client;


        context.Items["ApiKey"] =
            apiKey;




        _logger.LogInformation(
            "Client authenticated {Client}",
            client.Name);




        await _next(context);

    }








    private static bool IsPublicEndpoint(
        PathString path)
    {
        return
            path.StartsWithSegments("/swagger")
            ||
            path.StartsWithSegments("/health")
            ||
            path.StartsWithSegments("/metrics")
            ||
            path.StartsWithSegments("/api/admin");
    }








    private static async Task Unauthorized(
        HttpContext context,
        string message)
    {

        context.Response.StatusCode =
            StatusCodes.Status401Unauthorized;


        context.Response.ContentType =
            "application/json";



        await context.Response.WriteAsJsonAsync(
            new
            {
                error = new
                {
                    message,

                    type = "authentication_error",

                    code = "invalid_api_key"
                }
            });
    }








    private static string MaskKey(
        string key)
    {

        if (key.Length < 10)
            return "***";


        return
            $"{key[..5]}****{key[^5..]}";
    }
}