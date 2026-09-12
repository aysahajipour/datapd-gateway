using System.Net;

namespace DataPdAI.Gateway.Interfaces;

/// <summary>
/// Defines the retry policy used by the gateway
/// to determine whether a request should be
/// retried on another GPU node.
/// </summary>
public interface IRetryPolicy
{
    /// <summary>
    /// Determines whether an exception is retryable.
    /// </summary>
    bool ShouldRetry(Exception exception);

    /// <summary>
    /// Determines whether an HTTP response
    /// should trigger a retry.
    /// </summary>
    bool ShouldRetry(HttpStatusCode statusCode);
}
