namespace DataPdAI.Gateway.Interfaces;

public interface IWebPageFetcher
{
    Task<string?> FetchTextAsync(
        string url,
        CancellationToken cancellationToken = default);
}
