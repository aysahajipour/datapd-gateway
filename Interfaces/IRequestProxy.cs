using System.Net.Http;

namespace DataPdAI.Gateway.Interfaces;

public interface IRequestProxy
{
    Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken = default);
}
