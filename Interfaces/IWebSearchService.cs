using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface IWebSearchService
{
    Task<WebSearchResponse> SearchAsync(
        WebSearchRequest request,
        CancellationToken cancellationToken = default);
}
