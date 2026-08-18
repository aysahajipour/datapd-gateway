using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Contracts.Auth;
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
    private readonly IOtpService _otp;
    private readonly IGoogleAuthService _googleAuth;
    private readonly GoogleAuthenticationOptions _google;

    public AuthController(
        AuthService auth,
        IOtpService otp,
        IGoogleAuthService googleAuth,
        IOptions<GoogleAuthenticationOptions> google)
    {
        _auth = auth;
        _otp = otp;
        _googleAuth = googleAuth;
        _google = google.Value;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        try
        {
            var token = await _auth.Register(request);

            return Ok(new
            {
                token
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                error = ex.Message
            });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new
            {
                error = ex.Message
            });
        }
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        try
        {
            var token = await _auth.Login(request);

            return Ok(new
            {
                token
            });
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(new
            {
                error = ex.Message
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                error = ex.Message
            });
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
    [EndpointDescription("Google redirects here after consent. The Gateway validates sub, email, and email_verified, then returns a DataPdAI JWT. This endpoint does not persist Google tokens.")]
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

        if (GoogleAuthHttpResponse.TryCreateSafeFrontendRedirect(
                _google.FrontendRedirectUrl,
                result.Token!,
                out var location))
        {
            return Redirect(location);
        }

        return Ok(new { token = result.Token });
    }

    [HttpPost("otp/request")]
    public async Task<IActionResult> RequestOtp(
        OtpRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _otp.RequestAsync(request.PhoneNumber, cancellationToken);
        if (result.Success)
            return Ok(new { message = result.Message });

        return StatusCode(result.StatusCode, new { error = result.Message });
    }

    [HttpPost("otp/verify")]
    public async Task<IActionResult> VerifyOtp(
        OtpVerifyDto request,
        CancellationToken cancellationToken)
    {
        var result = await _otp.VerifyAsync(request.PhoneNumber, request.Code, cancellationToken);
        if (result.Success)
            return Ok(new { token = result.Token });

        return StatusCode(result.StatusCode, new { error = result.Error });
    }
}
