using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface IWebSearchQueryService
{
    Task<WebSearchQueryResult> ExtractAsync(
        string userMessage,
        string model,
        CancellationToken cancellationToken = default);
}
