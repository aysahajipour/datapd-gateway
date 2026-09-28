using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface IWebSearchClient
{
    /// <summary>
    /// Queries the configured internal WebSearch service. Returns sanitized, bounded hits
    /// or throws <see cref="Exceptions.WebSearchException"/>.
    /// </summary>
    Task<IReadOnlyList<WebSearchHit>> SearchAsync(
        string query,
        CancellationToken cancellationToken);
}
