using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface IWebSearchOrchestrator
{
    Task<WebSearchResponse?> ApplyAsync(
        OpenAIChatRequest request,
        CancellationToken cancellationToken = default);
}
