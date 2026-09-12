using Microsoft.AspNetCore.Http;

namespace DataPdAI.Gateway.Interfaces;

public interface IRequestBuilder
{
    Task<HttpRequestMessage> BuildAsync(
        HttpContext context,
        string targetUrl,
        string modelOverride,
        CancellationToken cancellationToken = default);
}
