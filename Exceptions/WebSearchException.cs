namespace DataPdAI.Gateway.Exceptions;

public enum WebSearchFailure
{
    InvalidRequest,
    QueryMissing,
    Disabled,
    Timeout,
    Unavailable,
    AuthFailed,
    UpstreamError,
    InvalidResponse
}

/// <summary>
/// Raised only for requests that explicitly asked for web search. Messages are safe to return
/// to clients: they never contain upstream bodies, URLs with queries, or credentials.
/// </summary>
public sealed class WebSearchException : Exception
{
    public WebSearchException(WebSearchFailure failure, Exception? innerException = null)
        : base(Describe(failure).Message, innerException)
    {
        Failure = failure;
        (StatusCode, ErrorType, Code, _) = Describe(failure);
    }

    public WebSearchFailure Failure { get; }

    /// <summary>The caller's request was unusable; answering without search would not fix it.</summary>
    public bool IsRequestError => Failure is WebSearchFailure.InvalidRequest or WebSearchFailure.QueryMissing;

    public int StatusCode { get; }

    public string ErrorType { get; }

    public string Code { get; }

    private static (int StatusCode, string ErrorType, string Code, string Message) Describe(WebSearchFailure failure) =>
        failure switch
        {
            WebSearchFailure.InvalidRequest => (400, "invalid_request_error", "invalid_web_search",
                "web_search must be an object such as {\"enabled\": true}."),
            WebSearchFailure.QueryMissing => (400, "invalid_request_error", "web_search_query_missing",
                "web_search requires a non-empty user message to search for."),
            WebSearchFailure.Disabled => (503, "server_error", "web_search_disabled",
                "Web search is not enabled on this gateway. No web results were used."),
            WebSearchFailure.Timeout => (503, "server_error", "web_search_timeout",
                "Web search did not respond in time. No web results were used."),
            WebSearchFailure.Unavailable => (503, "server_error", "web_search_unavailable",
                "Web search is currently unavailable. No web results were used."),
            WebSearchFailure.AuthFailed => (502, "server_error", "web_search_auth_failed",
                "Web search rejected the gateway credentials. No web results were used."),
            WebSearchFailure.UpstreamError => (502, "server_error", "web_search_upstream_error",
                "Web search returned an error. No web results were used."),
            _ => (502, "server_error", "web_search_invalid_response",
                "Web search returned an invalid response. No web results were used.")
        };
}
