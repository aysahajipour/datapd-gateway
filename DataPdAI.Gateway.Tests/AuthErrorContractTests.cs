using System.Security.Claims;
using System.Text.Json;
using BCryptLib = BCrypt.Net.BCrypt;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Contracts.Auth;
using DataPdAI.Gateway.Controllers;
using DataPdAI.Gateway.Exceptions;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Services;
using DataPdAI.Gateway.Services.Sms;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Tests;

/// <summary>
/// The error/timing contract the sign-in UI depends on: machine-readable codes,
/// Retry-After for throttling, and absolute OTP deadlines.
/// </summary>
public sealed class AuthErrorContractTests
{
    private const string Phone = "09121234567";
    private const string NormalizedPhone = "9121234567";
    private const string Password = "Correct-Horse-9";

    [Fact]
    public async Task Login_WrongPassword_IsInvalidCredentials_NotPhoneLink()
    {
        var h = Harness.Create();
        h.SeedPasswordUser();

        var ex = await Assert.ThrowsAsync<AuthenticationFailedException>(
            () => h.Auth.Login(new LoginRequest { Phone = Phone, Password = "Wrong-Password-1" }));

        Assert.Equal(401, ex.StatusCode);
        Assert.Equal(AuthErrorCodes.InvalidCredentials, ex.Code);
    }

    [Fact]
    public async Task ResetPassword_UnknownPhone_LooksExactlyLikeAWrongCode()
    {
        var h = Harness.Create();
        h.SeedPasswordUser();
        await h.Auth.ForgotPasswordAsync(new ForgotPasswordRequest { Phone = Phone });

        var unknown = await Assert.ThrowsAsync<OtpInvalidException>(() => h.Auth.ResetPasswordAsync(
            new ResetPasswordRequest { Phone = "09351234567", Otp = "123456", NewPassword = "New-Password-77", ConfirmPassword = "New-Password-77" }));
        var wrong = await Assert.ThrowsAsync<OtpInvalidException>(() => h.Auth.ResetPasswordAsync(
            new ResetPasswordRequest { Phone = Phone, Otp = WrongCodeFor(h.Sms.LastCode!), NewPassword = "New-Password-77", ConfirmPassword = "New-Password-77" }));

        Assert.Equal(wrong.StatusCode, unknown.StatusCode);
        Assert.Equal(wrong.Code, unknown.Code);
        Assert.Equal(wrong.ClientMessage, unknown.ClientMessage);
    }

    [Fact]
    public async Task SettingsPhoneVerification_StillFallsBackFromLinkPhoneChallenge()
    {
        var h = Harness.Create();
        var user = h.SeedPasswordUser(phone: null);

        await h.Auth.SendPhoneVerificationOtpAsync(user.Id, Phone);
        await h.Auth.VerifyPhoneAsync(user.Id, h.Sms.LastCode!);

        Assert.True(h.Db.Users.Single(x => x.Id == user.Id).PhoneVerified);
    }

    [Fact]
    public async Task SendOtp_RegistrationForTakenPhone_Returns409PhoneInUse()
    {
        var h = Harness.Create();
        h.SeedPasswordUser();

        var result = await h.Controller.SendOtp(
            new SendOtpRequest { Purpose = "register", Destination = Phone },
            CancellationToken.None);

        var (status, body) = Read(result);
        Assert.Equal(409, status);
        Assert.Equal(AuthErrorCodes.PhoneInUse, body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task SendOtp_Success_ReturnsServerDeadlines()
    {
        var h = Harness.Create(cooldownSeconds: 60);

        var result = await h.Controller.SendOtp(
            new SendOtpRequest { Purpose = "register", Destination = Phone },
            CancellationToken.None);

        var (status, body) = Read(result);
        Assert.Equal(200, status);
        Assert.True(body.GetProperty("sent").GetBoolean());
        var serverTime = body.GetProperty("serverTimeUtc").GetDateTime();
        var expires = body.GetProperty("expiresAtUtc").GetDateTime();
        var resend = body.GetProperty("resendAvailableAtUtc").GetDateTime();
        Assert.InRange((expires - serverTime).TotalSeconds, 115, 121);
        Assert.InRange((resend - serverTime).TotalSeconds, 55, 61);
        Assert.Equal(h.Db.OtpChallenges.Single().ExpiresAt, expires.ToUniversalTime());
    }

    [Fact]
    public async Task SendOtp_Cooldown_Returns429WithRetryAfter()
    {
        var h = Harness.Create(cooldownSeconds: 60);
        var request = new SendOtpRequest { Purpose = "register", Destination = Phone };
        await h.Controller.SendOtp(request, CancellationToken.None);

        var result = await h.Controller.SendOtp(request, CancellationToken.None);

        var (status, body) = Read(result);
        Assert.Equal(429, status);
        Assert.Equal(AuthErrorCodes.OtpRateLimited, body.GetProperty("code").GetString());
        var retryAfter = body.GetProperty("retryAfterSeconds").GetInt32();
        Assert.InRange(retryAfter, 1, 60);
        Assert.Equal(retryAfter.ToString(), h.Controller.Response.Headers.RetryAfter.ToString());
    }

    [Fact]
    public async Task ForgotPassword_UnknownPhone_HasTheSameShapeAsARealSend()
    {
        var h = Harness.Create(cooldownSeconds: 60);

        var result = await h.Controller.ForgotPassword(
            new ForgotPasswordRequest { Phone = Phone },
            CancellationToken.None);

        var (status, body) = Read(result);
        Assert.Equal(200, status);
        Assert.True(body.GetProperty("sent").GetBoolean());
        Assert.True(body.TryGetProperty("expiresAtUtc", out _));
        Assert.True(body.TryGetProperty("resendAvailableAtUtc", out _));
        Assert.True(body.TryGetProperty("serverTimeUtc", out _));
        Assert.Equal(0, h.Sms.SendCount);
    }

    [Fact]
    public async Task ResetPassword_WrongCode_ReturnsOtpInvalidCode()
    {
        var h = Harness.Create();
        h.SeedPasswordUser();
        await h.Auth.ForgotPasswordAsync(new ForgotPasswordRequest { Phone = Phone });

        var result = await h.Controller.ResetPassword(
            new ResetPasswordRequest { Phone = Phone, Otp = WrongCodeFor(h.Sms.LastCode!), NewPassword = "New-Password-77", ConfirmPassword = "New-Password-77" },
            CancellationToken.None);

        var (status, body) = Read(result);
        Assert.Equal(401, status);
        Assert.Equal(AuthErrorCodes.OtpInvalid, body.GetProperty("code").GetString());
        Assert.DoesNotContain(h.Sms.LastCode!, body.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public void Session_ValidPrincipal_ReturnsUserAndExpiry()
    {
        var h = Harness.Create();
        var userId = Guid.NewGuid();
        var exp = DateTimeOffset.UtcNow.AddMinutes(10).ToUnixTimeSeconds();
        h.Controller.ControllerContext.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("exp", exp.ToString())
        ], "Bearer"));

        var (status, body) = Read(h.Controller.Session());

        Assert.Equal(200, status);
        Assert.Equal(userId, body.GetProperty("userId").GetGuid());
        Assert.Equal(
            DateTimeOffset.FromUnixTimeSeconds(exp).UtcDateTime,
            body.GetProperty("expiresAtUtc").GetDateTime().ToUniversalTime());
    }

    [Fact]
    public void Session_EndpointRequiresAuthorization()
    {
        var method = typeof(AuthController).GetMethod(nameof(AuthController.Session))!;

        Assert.NotEmpty(method.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), false));
        Assert.Empty(method.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute), false));
    }

    [Fact]
    public void Session_WithoutGatewaySubject_Is401()
    {
        var h = Harness.Create();

        var (status, _) = Read(h.Controller.Session());

        Assert.Equal(401, status);
    }

    private static string WrongCodeFor(string real) => real == "000000" ? "111111" : "000000";

    private static (int Status, JsonElement Body) Read(IActionResult result)
    {
        var objectResult = Assert.IsAssignableFrom<ObjectResult>(result);
        var json = JsonSerializer.SerializeToElement(objectResult.Value);
        return (objectResult.StatusCode ?? 200, json);
    }

    private sealed class Harness
    {
        public required GatewayDbContext Db { get; init; }
        public required AuthService Auth { get; init; }
        public required AuthController Controller { get; init; }
        public required CapturingSms Sms { get; init; }

        public static Harness Create(int cooldownSeconds = 0)
        {
            var db = new GatewayDbContext(new DbContextOptionsBuilder<GatewayDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options);
            var otpOptions = Options.Create(new OtpOptions
            {
                Enabled = true,
                Length = 6,
                ExpirationMinutes = 2,
                ResendCooldownSeconds = cooldownSeconds,
                MaxAttempts = 5,
                MaxSendsPerHour = 10,
                LinkTicketMinutes = 15
            });
            var smsOptions = Options.Create(new SmsOptions { Enabled = true, Provider = SmsOptions.ProviderMock });
            var sms = new CapturingSms();
            var otp = new OtpService(db, otpOptions, sms, smsOptions, NullLogger<OtpService>.Instance);
            var jwt = new JwtService(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Jwt:Key"] = "test-gateway-signing-key-that-is-long-enough!",
                    ["Jwt:Issuer"] = "DataPdAI.Gateway",
                    ["Jwt:Audience"] = "DataPdAI.Gateway",
                    ["Jwt:DurationInMinutes"] = "15"
                })
                .Build());
            var auth = new AuthService(db, jwt, otp, new PhoneLinkTicketService(db, otpOptions), NullLogger<AuthService>.Instance);
            var controller = new AuthController(
                auth,
                googleAuth: null!,
                tokenRevocation: null!,
                Options.Create(new GoogleAuthenticationOptions()),
                otpOptions,
                smsOptions,
                new TestEnvironment(),
                NullLogger<AuthController>.Instance)
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
            };

            return new Harness { Db = db, Auth = auth, Controller = controller, Sms = sms };
        }

        public UserEntity SeedPasswordUser(string? phone = NormalizedPhone)
        {
            var user = new UserEntity
            {
                Id = Guid.NewGuid(),
                Name = "Test User",
                PasswordHash = BCryptLib.HashPassword(Password),
                Phone = phone,
                NormalizedPhone = phone,
                PhoneVerified = phone is not null,
                PhoneVerifiedAt = phone is null ? null : DateTime.UtcNow,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            Db.Users.Add(user);
            Db.SaveChanges();
            return user;
        }
    }

    private sealed class CapturingSms : ISmsSender
    {
        public int SendCount { get; private set; }
        public string? LastCode { get; private set; }

        public Task SendOtpAsync(string phoneNumber, string otpCode, CancellationToken cancellationToken = default)
        {
            SendCount++;
            LastCode = otpCode;
            return Task.CompletedTask;
        }
    }

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = string.Empty;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "DataPdAI.Gateway.Tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = string.Empty;
        public string EnvironmentName { get; set; } = "Production";
    }
}
