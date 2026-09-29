using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface IWebSearchAugmenter
{
    /// <summary>
    /// Runs one web search for the latest user message and injects a delimited
    /// context block into <paramref name="request"/>.
    /// </summary>
    Task<WebSearchAugmentation> AugmentAsync(
        OpenAIChatRequest request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Tells the model that search was attempted but unavailable, so it answers without
    /// web sources and never cites any.
    /// </summary>
    WebSearchAugmentation ApplyUnavailable(OpenAIChatRequest request, string failureCode);
}
