using System.Text.Json;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

public class OpenAIRequestParser : IOpenAIRequestParser
{
    private readonly ILogger<OpenAIRequestParser> _logger;


    public OpenAIRequestParser(
        ILogger<OpenAIRequestParser> logger)
    {
        _logger = logger;
    }



    public async Task<OpenAIChatRequest?> ParseAsync(
        HttpContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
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
                await reader.ReadToEndAsync(
                    cancellationToken);



            if (context.Request.Body.CanSeek)
            {
                context.Request.Body.Position = 0;
            }



            if (string.IsNullOrWhiteSpace(body))
            {
                return null;
            }



            var result =
                JsonSerializer.Deserialize<OpenAIChatRequest>(
                    body,
                    new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });



            return result;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(
                ex,
                "Invalid OpenAI request body");


            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed parsing OpenAI request");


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
