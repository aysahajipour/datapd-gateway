namespace DataPdAI.Gateway.Exceptions;

/// <summary>
/// Base type for expected auth failures mapped to safe HTTP responses.
/// Messages on these types are client-facing and must never contain secrets.
/// </summary>
public class AuthException : Exception
{
    public int StatusCode { get; }

    public string ClientMessage { get; }

    public AuthException(int statusCode, string clientMessage)
        : base(clientMessage)
    {
        StatusCode = statusCode;
        ClientMessage = clientMessage;
    }
}

public sealed class AuthenticationFailedException : AuthException
{
    public AuthenticationFailedException()
        : base(StatusCodes.Status401Unauthorized, "Authentication failed.")
    {
    }
}

public sealed class InvalidAuthRequestException : AuthException
{
    public InvalidAuthRequestException(string message)
        : base(StatusCodes.Status400BadRequest, message)
    {
    }
}

public sealed class PhoneInUseException : AuthException
{
    public PhoneInUseException()
        : base(StatusCodes.Status409Conflict, "Phone number is already in use.")
    {
    }
}

public sealed class OtpUnavailableException : AuthException
{
    public OtpUnavailableException()
        : base(StatusCodes.Status404NotFound, "OTP authentication is not available.")
    {
    }
}

public sealed class OtpRateLimitedException : AuthException
{
    public OtpRateLimitedException(string message)
        : base(StatusCodes.Status429TooManyRequests, message)
    {
    }
}

public sealed class SmsUnavailableException : AuthException
{
    public SmsUnavailableException(string? message = null)
        : base(
            StatusCodes.Status503ServiceUnavailable,
            message ?? "Unable to send verification code. Please try again later.")
    {
    }
}

public sealed class GoogleAuthUnavailableException : AuthException
{
    public GoogleAuthUnavailableException()
        : base(StatusCodes.Status404NotFound, "Google authentication is not available.")
    {
    }
}

public sealed class GoogleLinkingRequiredException : AuthException
{
    public GoogleLinkingRequiredException()
        : base(StatusCodes.Status409Conflict, GoogleAuthMessages.LinkingRequired)
    {
    }
}

public sealed class GoogleDomainForbiddenException : AuthException
{
    public GoogleDomainForbiddenException()
        : base(StatusCodes.Status403Forbidden, "Google account domain is not allowed.")
    {
    }
}

/// <summary>
/// Client-facing strings shared by the Google sign-in surfaces.
/// </summary>
public static class GoogleAuthMessages
{
    public const string GenericFailure = "Google authentication failed.";

    public const string LinkingRequired = "Google sign-in is not linked to this account.";
}
