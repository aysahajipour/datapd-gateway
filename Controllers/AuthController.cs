using System.Security.Claims;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Contracts.Auth;
using DataPdAI.Gateway.Exceptions;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly AuthService _auth;
    private readonly IGoogleAuthService _googleAuth;
    private readonly ITokenRevocationService _tokenRevocation;
    private readonly GoogleAuthenticationOptions _google;
    private readonly OtpOptions _otpOptions;
    private readonly SmsOptions _smsOptions;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        AuthService auth,
        IGoogleAuthService googleAuth,
        ITokenRevocationService tokenRevocation,
        IOptions<GoogleAuthenticationOptions> google,
        IOptions<OtpOptions> otpOptions,
        IOptions<SmsOptions> smsOptions,
        IWebHostEnvironment environment,
        ILogger<AuthController> logger)
    {
        _auth = auth;
        _googleAuth = googleAuth;
        _tokenRevocation = tokenRevocation;
        _google = google.Value;
        _otpOptions = otpOptions.Value;
        _smsOptions = smsOptions.Value;
        _environment = environment;
        _logger = logger;
    }

    // ==================================================
    // Discovery
    // ==================================================

    [AllowAnonymous]
    [HttpGet("options")]
    [EndpointSummary("Auth capabilities")]
    [EndpointDescription("Feature switches the sign-in UI needs before rendering. Contains no secrets.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult Options() => Ok(new
    {
        googleEnabled = _google.Enabled,
        googleClientId = _google.ClientId ?? string.Empty,
        otpEnabled = _otpOptions.Enabled,
        otpExpirationMinutes = _otpOptions.ExpirationMinutes <= 0 ? 2 : _otpOptions.ExpirationMinutes,
        otpResendCooldownSeconds = _otpOptions.ResendCooldownSeconds,
        localSms = _environment.IsDevelopment() && _smsOptions.IsLocalFileProvider
    });

    // ==================================================
    // Password + phone
    // ==================================================

    [AllowAnonymous]
    [HttpPost("register")]
    [EndpointSummary("Register with phone + OTP")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(
        RegisterRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var token = await _auth.Register(request, cancellationToken);
            return Ok(new { token });
        }
        catch (AuthException ex)
        {
            return Error(ex);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Register failed");
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { error = "Registration failed." });
        }
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [EndpointSummary("Sign in with phone + password")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var token = await _auth.Login(request, cancellationToken);
            return Ok(new { token });
        }
        catch (AuthException ex)
        {
            return Error(ex);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Login failed");
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { error = "Authentication failed." });
        }
    }

    // ==================================================
    // OTP
    // ==================================================

    [AllowAnonymous]
    [HttpPost("otp/send")]
    [EndpointSummary("Send an SMS OTP")]
    [EndpointDescription("PhoneVerification requires a Bearer JWT. LinkPhone accepts either a Bearer JWT or the Google linkToken.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> SendOtp(
        [FromBody] SendOtpRequest? request,
        CancellationToken cancellationToken)
    {
        try
        {
            if (request is null ||
                string.IsNullOrWhiteSpace(request.Purpose) ||
                string.IsNullOrWhiteSpace(request.Destination))
            {
                return BadRequest(new { error = "purpose and destination are required." });
            }

            if (!string.IsNullOrWhiteSpace(request.Channel) &&
                !string.Equals(request.Channel, "sms", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { error = "Only sms channel is supported." });
            }

            var purpose = OtpPurposes.Normalize(request.Purpose)
                ?? throw new InvalidAuthRequestException("Invalid OTP purpose.");

            var userId = CurrentUserId();

            // PhoneVerification is authenticated-only; LinkPhone also accepts a link ticket.
            if (purpose == OtpPurposes.PhoneVerification && userId is null)
                return Unauthorized(new { error = "Authentication failed." });

            if (purpose == OtpPurposes.LinkPhone &&
                userId is null &&
                string.IsNullOrWhiteSpace(request.LinkToken))
            {
                return Unauthorized(new { error = "Authentication failed." });
            }

            var dispatch = await _auth.SendOtpForPurposeAsync(
                purpose,
                request.Destination,
                userId,
                request.LinkToken,
                cancellationToken);

            return Sent(dispatch);
        }
        catch (AuthException ex)
        {
            return Error(ex);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "OTP send failed");
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { error = "Unable to send verification code." });
        }
    }

    [AllowAnonymous]
    [HttpPost("verify-phone")]
    [EndpointSummary("Verify a phone number")]
    [EndpointDescription("Google link: send linkToken + code and receive the access token. Authenticated settings: send a Bearer JWT + code.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> VerifyPhone(
        [FromBody] VerifyPhoneRequest? request,
        CancellationToken cancellationToken)
    {
        try
        {
            if (request is null || string.IsNullOrWhiteSpace(request.Code))
                return BadRequest(new { error = "code is required." });

            if (!string.IsNullOrWhiteSpace(request.LinkToken))
            {
                var token = await _auth.CompletePhoneLinkAsync(
                    request.LinkToken,
                    request.Code,
                    request.Phone,
                    cancellationToken);

                return Ok(new { phoneVerified = true, token });
            }

            var userId = CurrentUserId();
            if (userId is null)
                return Unauthorized(new { error = "Authentication failed." });

            await _auth.VerifyPhoneAsync(userId.Value, request.Code, cancellationToken);
            return Ok(new { phoneVerified = true });
        }
        catch (AuthException ex)
        {
            return Error(ex);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Phone verify failed");
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { error = "Phone verification failed." });
        }
    }

    /// <summary>Alias of verify-phone for the Google link step.</summary>
    [AllowAnonymous]
    [HttpPost("complete-link")]
    [EndpointSummary("Finish Google phone linking")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> CompleteLink(
        [FromBody] VerifyPhoneRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.LinkToken))
            return BadRequest(new { error = "linkToken is required." });

        return await VerifyPhone(request, cancellationToken);
    }

    // ==================================================
    // Password reset
    // ==================================================

    [AllowAnonymous]
    [HttpPost("forgot-password")]
    [EndpointSummary("Start a password reset")]
    [EndpointDescription("Answers { sent: true } for unknown accounts. SMS/provider failures surface as 503 so the UI can retry without leaking OTP codes.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordRequest? request,
        CancellationToken cancellationToken)
    {
        try
        {
            var dispatch = await _auth.ForgotPasswordAsync(
                request ?? new ForgotPasswordRequest(),
                cancellationToken);
            return Sent(dispatch);
        }
        catch (SmsUnavailableException ex)
        {
            return Error(ex);
        }
        catch (OtpUnavailableException ex)
        {
            return Error(ex);
        }
        catch (OtpRateLimitedException ex)
        {
            return Error(ex);
        }
        catch (AuthException ex)
        {
            // Keep enumeration-safe for unexpected auth failures.
            _logger.LogWarning(ex, "Forgot password auth failure");
            return Sent(_auth.EstimateOtpDispatch());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Forgot password failed");
            return Sent(_auth.EstimateOtpDispatch());
        }
    }

    [AllowAnonymous]
    [HttpPost("reset-password")]
    [EndpointSummary("Complete a password reset")]
    [EndpointDescription("Rotates the password after OTP verification. Issues no token — the client must sign in again.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequest? request,
        CancellationToken cancellationToken)
    {
        try
        {
            if (request is null)
                return BadRequest(new { error = "Invalid reset request." });

            await _auth.ResetPasswordAsync(request, cancellationToken);
            return Ok(new { reset = true });
        }
        catch (AuthException ex)
        {
            return Error(ex);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Reset password failed");
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { error = "Password reset failed." });
        }
    }

    // ==================================================
    // Google
    // ==================================================

    [AllowAnonymous]
    [HttpPost("google")]
    [EndpointSummary("Google Identity Services sign-in")]
    [EndpointDescription("Validates a browser-issued idToken. Returns { token }, or { needsPhoneLink: true, linkToken } when the account still owes a verified phone.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> GoogleSignIn(
        [FromBody] GoogleSignInRequest? request,
        CancellationToken cancellationToken)
    {
        try
        {
            if (request is null || string.IsNullOrWhiteSpace(request.IdToken))
                return BadRequest(new { error = "idToken is required." });

            var result = await _googleAuth.SignInWithIdTokenAsync(
                request.IdToken,
                cancellationToken);

            if (!result.Success)
                return StatusCode(result.StatusCode, new { error = result.Error });

            if (result.NeedsPhoneLink)
                return Ok(new { needsPhoneLink = true, linkToken = result.LinkToken });

            return Ok(new { token = result.Token });
        }
        catch (AuthException ex)
        {
            return Error(ex);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Google sign-in failed");
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { error = GoogleAuthMessages.GenericFailure });
        }
    }

    [AllowAnonymous]
    [HttpGet("google")]
    [EndpointSummary("Start Google sign-in")]
    [EndpointDescription("Redirects the browser to Google OAuth 2.0 / OpenID Connect. After Google confirms identity, the Gateway issues its own HMAC-SHA256 JWT. Returns 404 when GoogleAuthentication:Enabled is false.")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GoogleLogin()
    {
        if (!_google.IsAvailable)
            return NotFound();

        var properties = new AuthenticationProperties
        {
            RedirectUri = _google.ResolvedCallbackPath
        };

        return Challenge(properties, GoogleAuthenticationOptions.AuthenticationScheme);
    }

    [AllowAnonymous]
    [HttpGet("google/callback")]
    [EndpointSummary("Google OAuth callback")]
    [EndpointDescription("Google redirects here after consent. The Gateway validates sub, email, and email_verified, then returns a DataPdAI JWT — or a phone-link ticket when the account has no verified phone. This endpoint does not persist Google tokens.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> GoogleCallback(CancellationToken cancellationToken)
    {
        if (!_google.IsAvailable)
            return NotFound();

        var authenticate = await HttpContext.AuthenticateAsync(GoogleAuthenticationOptions.ExternalScheme);
        if (!authenticate.Succeeded || authenticate.Principal is null)
            authenticate = await HttpContext.AuthenticateAsync(GoogleAuthenticationOptions.AuthenticationScheme);

        if (!authenticate.Succeeded || authenticate.Principal is null)
            return Unauthorized(new { error = GoogleAuthService.GenericFailure });

        if (!GoogleIdentityParser.TryCreate(authenticate.Principal, out var identity) || identity is null)
            return Unauthorized(new { error = GoogleAuthService.GenericFailure });

        var result = await _googleAuth.SignInAsync(identity, cancellationToken);
        if (!result.Success)
            return StatusCode(result.StatusCode, new { error = result.Error });

        if (result.NeedsPhoneLink)
        {
            if (GoogleAuthHttpResponse.TryCreateSafeFrontendRedirect(
                    _google.FrontendRedirectUrl,
                    result.LinkToken!,
                    out var linkLocation,
                    fragmentKey: "linkToken"))
            {
                return Redirect(linkLocation);
            }

            return Ok(new { needsPhoneLink = true, linkToken = result.LinkToken });
        }

        if (GoogleAuthHttpResponse.TryCreateSafeFrontendRedirect(
                _google.FrontendRedirectUrl,
                result.Token!,
                out var location))
        {
            return Redirect(location);
        }

        return Ok(new { token = result.Token });
    }

    // ==================================================
    // Account profile (caller only; the subject comes from the JWT, never the body)
    // ==================================================

    [HttpGet("me")]
    [Authorize]
    [EndpointSummary("Get the signed-in account profile")]
    [ProducesResponseType(typeof(AccountProfile), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetProfile(CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null)
            return Unauthorized(new { error = "Authentication failed.", code = AuthErrorCodes.AuthenticationFailed });

        try
        {
            return Ok(await _auth.GetProfileAsync(userId.Value, cancellationToken));
        }
        catch (AuthException ex)
        {
            return Error(ex);
        }
    }

    [HttpPatch("me")]
    [Authorize]
    [EndpointSummary("Update the signed-in account profile")]
    [EndpointDescription("Display name and email. The username is the sign-in email or mobile and is accepted only unchanged.")]
    [ProducesResponseType(typeof(AccountProfile), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateProfile(
        [FromBody] UpdateProfileRequest? request,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null)
            return Unauthorized(new { error = "Authentication failed.", code = AuthErrorCodes.AuthenticationFailed });

        if (request is null)
            return BadRequest(new { error = "A JSON body is required.", code = AuthErrorCodes.InvalidRequest });

        try
        {
            return Ok(await _auth.UpdateProfileAsync(
                userId.Value,
                request,
                User.FindFirstValue(ClaimTypes.Name),
                cancellationToken));
        }
        catch (AuthException ex)
        {
            return Error(ex);
        }
    }

    /// <summary>
    /// Session introspection for trusted services (the Platform) that accept Gateway JWTs.
    /// Revocation is enforced by JwtBearer <c>OnTokenValidated</c>, so a signed-out token gets 401 here.
    /// </summary>
    [HttpGet("session")]
    [Authorize]
    [EndpointSummary("Validate the current session")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult Session()
    {
        var userId = CurrentUserId();
        if (userId is null)
            return Unauthorized(new { error = "Authentication failed.", code = AuthErrorCodes.AuthenticationFailed });

        DateTime? expiresAtUtc = long.TryParse(User.FindFirstValue("exp"), out var expSeconds) && expSeconds > 0
            ? DateTimeOffset.FromUnixTimeSeconds(expSeconds).UtcDateTime
            : null;

        return Ok(new { userId, expiresAtUtc, isAdmin = User.IsInRole(DataPdAI.Gateway.Configuration.SecurityOptions.AdminRole) });
    }

    /// <summary>
    /// Sign out: revoke the current JWT <c>jti</c> in PostgreSQL, then client clears storage.
    /// Legacy tokens without jti still return 204 so the browser can clear locally.
    /// </summary>
    [HttpPost("logout")]
    [Authorize]
    [EndpointSummary("Sign out of the current session")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null)
            return Unauthorized(new { error = "Authentication failed." });

        var jti =
            User.FindFirstValue(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Jti)
            ?? User.FindFirstValue("jti");

        if (!string.IsNullOrWhiteSpace(jti))
        {
            var expires = DateTime.UtcNow.AddDays(7);
            var expClaim = User.FindFirstValue("exp");
            if (long.TryParse(expClaim, out var expSeconds) && expSeconds > 0)
            {
                expires = DateTimeOffset.FromUnixTimeSeconds(expSeconds).UtcDateTime;
            }

            await _tokenRevocation.RevokeAsync(jti, userId, expires, cancellationToken);
        }

        return NoContent();
    }

    private Guid? CurrentUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(claim, out var userId) ? userId : null;
    }

    private IActionResult Error(AuthException ex)
    {
        if (ex.RetryAfterSeconds is int retryAfter)
            Response.Headers.RetryAfter = retryAfter.ToString(System.Globalization.CultureInfo.InvariantCulture);

        return StatusCode(ex.StatusCode, new
        {
            error = ex.ClientMessage,
            code = ex.Code,
            retryAfterSeconds = ex.RetryAfterSeconds
        });
    }

    private IActionResult Sent(OtpDispatch dispatch) => Ok(new
    {
        sent = true,
        expiresAtUtc = dispatch.ExpiresAtUtc,
        resendAvailableAtUtc = dispatch.ResendAvailableAtUtc,
        serverTimeUtc = DateTime.UtcNow
    });
}
