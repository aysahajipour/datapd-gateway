using System.Net;
using DataPdAI.Gateway.Interfaces;

namespace DataPdAI.Gateway.Services;

/// <summary>
/// Default implementation of the gateway retry policy.
/// Determines whether a request should be retried on another node.
/// </summary>
public class DefaultRetryPolicy : IRetryPolicy
{
    public bool ShouldRetry(Exception exception)
    {
        return exception switch
        {
            HttpRequestException => true,
            TaskCanceledException => true,
            _ => false
        };
    }

    public bool ShouldRetry(HttpStatusCode statusCode)
    {
        return statusCode switch
        {
            HttpStatusCode.BadGateway => true,          // 502
            HttpStatusCode.ServiceUnavailable => true,  // 503
            HttpStatusCode.GatewayTimeout => true,      // 504

            _ => false
        };
    }
}
