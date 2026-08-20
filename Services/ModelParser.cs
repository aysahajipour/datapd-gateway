using System.Text.Json;
using DataPdAI.Gateway.Interfaces;

namespace DataPdAI.Gateway.Services;

public class ModelParser : IModelParser
{
    private readonly ILogger<ModelParser> _logger;

    public ModelParser(
        ILogger<ModelParser> logger)
    {
        _logger = logger;
    }

    public async Task<string?> GetModelAsync(
        HttpContext context)
    {
        try
        {
            // The controller already parsed the request body
            // through ASP.NET Core model binding.
            if (context.Items.TryGetValue(
                    "Model",
                    out var modelValue))
            {
                var model =
                    modelValue?.ToString();

                if (!string.IsNullOrWhiteSpace(model))
                {
                    _logger.LogInformation(
                        "MODEL FROM CONTROLLER => {Model}",
                        model);

                    return model;
                }
            }

            // Fallback:
            // Try reading the raw body if it is still available.
            context.Request.EnableBuffering();

            if (context.Request.Body.CanSeek)
            {
                context.Request.Body.Position = 0;
            }

            using var reader =
                new StreamReader(
                    context.Request.Body,
                    leaveOpen: true);

            var body =
                await reader.ReadToEndAsync();

            _logger.LogDebug(
                "Fallback chat body length {Length}",
                body.Length);

            if (context.Request.Body.CanSeek)
            {
                context.Request.Body.Position = 0;
            }

            if (string.IsNullOrWhiteSpace(body))
            {
                return null;
            }

            using var json =
                JsonDocument.Parse(body);

            if (!json.RootElement.TryGetProperty(
                    "model",
                    out var modelProperty))
            {
                return null;
            }

            if (modelProperty.ValueKind !=
                JsonValueKind.String)
            {
                return null;
            }

            return modelProperty.GetString();
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(
                ex,
                "Invalid OpenAI request JSON while parsing model");

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Unexpected error while parsing model");

            return null;
        }
        finally
        {
            if (context.Request.Body.CanSeek)
            {
                context.Request.Body.Position = 0;
            }
        }
    }
}
