namespace DataPdAI.Gateway.Exceptions;

/// <summary>
/// Stable machine-readable codes returned next to <c>error</c> so clients can localize
/// auth failures without parsing English messages.
/// </summary>
public static class AuthErrorCodes
{
    public const string AuthenticationFailed = "authentication_failed";
    public const string InvalidCredentials = "invalid_credentials";
    public const string InvalidRequest = "invalid_request";
    public const string OtpInvalid = "otp_invalid";
    public const string OtpRateLimited = "otp_rate_limited";
    public const string OtpAttemptsExceeded = "otp_attempts_exceeded";
    public const string OtpUnavailable = "otp_unavailable";
    public const string SmsUnavailable = "sms_unavailable";
    public const string PhoneInUse = "phone_in_use";
    public const string EmailInUse = "email_in_use";
    public const string LinkTokenInvalid = "link_token_invalid";
    public const string GoogleUnavailable = "google_unavailable";
    public const string GoogleLinkingRequired = "google_linking_required";
    public const string GoogleDomainForbidden = "google_domain_forbidden";
}

/// <summary>
/// Base type for expected auth failures mapped to safe HTTP responses.
/// Messages on these types are client-facing and must never contain secrets.
/// </summary>
public class AuthException : Exception
{
    public int StatusCode { get; }

    public string ClientMessage { get; }

    public string Code { get; }

    public int? RetryAfterSeconds { get; }

    public AuthException(
        int statusCode,
        string clientMessage,
        string code = AuthErrorCodes.AuthenticationFailed,
        int? retryAfterSeconds = null)
        : base(clientMessage)
    {
        StatusCode = statusCode;
        ClientMessage = clientMessage;
        Code = code;
        RetryAfterSeconds = retryAfterSeconds;
    }
}

public sealed class AuthenticationFailedException : AuthException
{
    public AuthenticationFailedException(string code = AuthErrorCodes.AuthenticationFailed)
        : base(StatusCodes.Status401Unauthorized, "Authentication failed.", code)
    {
    }
}

/// <summary>
/// Wrong, expired, already-used, or missing OTP. Deliberately one shape for all cases so
/// responses do not reveal which challenge state (or account) exists.
/// </summary>
public sealed class OtpInvalidException : AuthException
{
    public OtpInvalidException()
        : base(
            StatusCodes.Status401Unauthorized,
            "Invalid or expired verification code.",
            AuthErrorCodes.OtpInvalid)
    {
    }
}

public sealed class InvalidAuthRequestException : AuthException
{
    public InvalidAuthRequestException(string message)
        : base(StatusCodes.Status400BadRequest, message, AuthErrorCodes.InvalidRequest)
    {
    }
}

public sealed class PhoneInUseException : AuthException
{
    public PhoneInUseException()
        : base(StatusCodes.Status409Conflict, "Phone number is already in use.", AuthErrorCodes.PhoneInUse)
    {
    }
}

public sealed class OtpUnavailableException : AuthException
{
    public OtpUnavailableException()
        : base(StatusCodes.Status404NotFound, "OTP authentication is not available.", AuthErrorCodes.OtpUnavailable)
    {
    }
}

public sealed class OtpRateLimitedException : AuthException
{
    public OtpRateLimitedException(
        string message,
        int? retryAfterSeconds = null,
        string code = AuthErrorCodes.OtpRateLimited)
        : base(StatusCodes.Status429TooManyRequests, message, code, retryAfterSeconds)
    {
    }
}

public sealed class SmsUnavailableException : AuthException
{
    public SmsUnavailableException(string? message = null)
        : base(
            StatusCodes.Status503ServiceUnavailable,
            message ?? "Unable to send verification code. Please try again later.",
            AuthErrorCodes.SmsUnavailable)
    {
    }
}

public sealed class GoogleAuthUnavailableException : AuthException
{
    public GoogleAuthUnavailableException()
        : base(StatusCodes.Status404NotFound, "Google authentication is not available.", AuthErrorCodes.GoogleUnavailable)
    {
    }
}

public sealed class GoogleLinkingRequiredException : AuthException
{
    public GoogleLinkingRequiredException()
        : base(StatusCodes.Status409Conflict, GoogleAuthMessages.LinkingRequired, AuthErrorCodes.GoogleLinkingRequired)
    {
    }
}

public sealed class GoogleDomainForbiddenException : AuthException
{
    public GoogleDomainForbiddenException()
        : base(StatusCodes.Status403Forbidden, "Google account domain is not allowed.", AuthErrorCodes.GoogleDomainForbidden)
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
