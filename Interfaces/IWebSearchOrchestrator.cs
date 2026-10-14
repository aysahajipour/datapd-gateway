using DataPdAI.Gateway.Models;
using Microsoft.AspNetCore.Http;

namespace DataPdAI.Gateway.Interfaces;

public interface IWebSearchOrchestrator
{
    Task<HttpResponseMessage> ExecuteAsync(
        OpenAIChatRequest request,
        HttpContext httpContext,
        CancellationToken cancellationToken);
}
