using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface IOpenAIRequestParser
{
    Task<OpenAIChatRequest?> ParseAsync(
        HttpContext context,
        CancellationToken cancellationToken = default);
}
