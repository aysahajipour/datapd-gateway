using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BCryptLib = BCrypt.Net.BCrypt;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Contracts.Auth;
using DataPdAI.Gateway.Controllers;
using DataPdAI.Gateway.Exceptions;
using DataPdAI.Gateway.Interfaces;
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
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Tests;

public sealed class GoogleAuthTests
{
    private const string GoogleSub = "google-sub-123";
    private const string GoogleEmail = "google-user@example.com";
    private const string SecretCanary = "google-client-secret-should-never-appear";
    private const string TestPhone = "9121234567";

    [Fact]
    public void GoogleLogin_WhenDisabled_ReturnsNotFound()
    {
        var controller = CreateController(enabled: false);

        var result = controller.GoogleLogin();

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public void GoogleLogin_WhenEnabled_ChallengesGoogleScheme()
    {
        var controller = CreateController(enabled: true);

        var result = Assert.IsType<ChallengeResult>(controller.GoogleLogin());

        Assert.Contains(GoogleAuthenticationOptions.AuthenticationScheme, result.AuthenticationSchemes);
        Assert.Equal("/api/auth/google/callback", result.Properties?.RedirectUri);
    }

    [Fact]
    public async Task GoogleCallback_WhenDisabled_ReturnsNotFound()
    {
        var controller = CreateController(enabled: false);

        var result = await controller.GoogleCallback(CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task SignIn_ExistingGoogleSubject_ReturnsJwt_AndUpdatesLastLogin()
    {
        var (service, db, jwt) = CreateService();
        var user = SeedGoogleUser(db, lastLogin: DateTime.UtcNow.AddDays(-2), phoneVerified: true);
        await db.SaveChangesAsync();

        var result = await service.SignInAsync(VerifiedIdentity());

        Assert.True(result.Success);
        Assert.False(result.NeedsPhoneLink);
        Assert.False(string.IsNullOrWhiteSpace(result.Token));
        Assert.Equal(1, db.Users.Count());

        var refreshed = await db.Users.AsNoTracking().SingleAsync();
        Assert.Equal(user.Id, refreshed.Id);
        Assert.NotNull(refreshed.LastLogin);
        Assert.True(refreshed.LastLogin > DateTime.UtcNow.AddMinutes(-1));

        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(result.Token);
        var expected = jwt.GenerateToken(user);
        var expectedJwt = new JwtSecurityTokenHandler().ReadJwtToken(expected);
        Assert.Equal(
            expectedJwt.Subject is { Length: > 0 } ? expectedJwt.Subject : expectedJwt.Claims.First(c => c.Type.Contains("nameidentifier", StringComparison.OrdinalIgnoreCase)).Value,
            parsed.Subject is { Length: > 0 } ? parsed.Subject : parsed.Claims.First(c => c.Type.Contains("nameidentifier", StringComparison.OrdinalIgnoreCase)).Value);
        Assert.Contains(parsed.Claims, c => c.Type.Contains("email", StringComparison.OrdinalIgnoreCase) && c.Value == GoogleEmail);
    }

    [Fact]
    public async Task SignIn_UnknownGoogleUser_CreatesUser()
    {
        var (service, db, _) = CreateService(otpEnabled: false);

        var result = await service.SignInAsync(VerifiedIdentity(name: "Ada Lovelace"));

        Assert.True(result.Success);
        Assert.False(result.NeedsPhoneLink);
        var user = Assert.Single(db.Users);
        Assert.Equal(GoogleSub, user.GoogleSubjectId);
        Assert.Equal(GoogleEmail, user.Email);
        Assert.Equal("Ada Lovelace", user.Name);
        Assert.False(string.IsNullOrWhiteSpace(user.PasswordHash));
        Assert.NotEqual("Ada Lovelace", user.PasswordHash);
        Assert.NotNull(user.LastLogin);
        Assert.False(string.IsNullOrWhiteSpace(result.Token));
    }

    [Fact]
    public async Task SignIn_WhenOtpEnabled_AndPhoneUnverified_ReturnsNeedsPhoneLink()
    {
        var (service, db, _) = CreateService(otpEnabled: true);

        var result = await service.SignInAsync(VerifiedIdentity(name: "Ada Lovelace"));

        Assert.True(result.Success);
        Assert.True(result.NeedsPhoneLink);
        Assert.False(string.IsNullOrWhiteSpace(result.LinkToken));
        Assert.Null(result.Token);
        Assert.Single(db.Users);
        Assert.Equal(1, db.PhoneLinkTickets.Count());
    }

    [Fact]
    public async Task SignIn_UnverifiedEmail_IsRejected()
    {
        var (service, db, _) = CreateService();

        var result = await service.SignInAsync(VerifiedIdentity() with { EmailVerified = false });

        Assert.False(result.Success);
        Assert.Equal(StatusCodes.Status401Unauthorized, result.StatusCode);
        Assert.Empty(db.Users);
        Assert.Null(result.Token);
    }

    [Fact]
    public async Task SignIn_ExistingEmailWithoutGoogleSubject_RequiresLinking()
    {
        var (service, db, _) = CreateService();
        db.Users.Add(new UserEntity
        {
            Id = Guid.NewGuid(),
            Email = GoogleEmail,
            Name = "Password User",
            PasswordHash = "hash",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var result = await service.SignInAsync(VerifiedIdentity());

        Assert.False(result.Success);
        Assert.Equal(StatusCodes.Status409Conflict, result.StatusCode);
        Assert.Equal(GoogleAuthService.LinkingRequired, result.Error);
        Assert.Null(Assert.Single(db.Users).GoogleSubjectId);
    }

    [Fact]
    public async Task SignIn_ExistingGoogleSubject_DoesNotCreateDuplicate()
    {
        var (service, db, _) = CreateService();
        SeedGoogleUser(db, phoneVerified: true);
        await db.SaveChangesAsync();

        await service.SignInAsync(VerifiedIdentity());
        await service.SignInAsync(VerifiedIdentity());

        Assert.Equal(1, db.Users.Count());
    }

    [Fact]
    public async Task SignIn_DoesNotLogClientSecret()
    {
        var (service, _, _, logger) = CreateServiceWithLogger();

        await service.SignInAsync(VerifiedIdentity());

        Assert.DoesNotContain(logger.Messages, m => m.Contains(SecretCanary, StringComparison.Ordinal));
        Assert.DoesNotContain(logger.Messages, m => m.Contains("ClientSecret", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task SignInWithIdTokenAsync_DelegatesToValidator()
    {
        var db = CreateDb();
        var jwt = CreateJwt();
        var validator = new StubIdTokenValidator(VerifiedIdentity());
        var service = new GoogleAuthService(
            db,
            jwt,
            validator,
            new PhoneLinkTicketService(db, Options.Create(new OtpOptions())),
            Options.Create(new OtpOptions { Enabled = false }),
            new ListLogger<GoogleAuthService>());

        var result = await service.SignInWithIdTokenAsync("id-token-value");

        Assert.True(result.Success);
        Assert.Equal("id-token-value", validator.LastToken);
        Assert.Single(db.Users);
    }

    [Fact]
    public async Task EmailPasswordLogin_StillWorks_WhenGoogleSubjectIsNull()
    {
        var db = CreateDb();
        var jwt = CreateJwt();
        const string password = "TestPass123!";
        db.Users.Add(new UserEntity
        {
            Id = Guid.NewGuid(),
            Email = "password@example.com",
            Name = "Password User",
            PasswordHash = BCryptLib.HashPassword(password),
            Phone = TestPhone,
            NormalizedPhone = TestPhone,
            PhoneVerified = true,
            PhoneVerifiedAt = DateTime.UtcNow,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var auth = new AuthService(
            db,
            jwt,
            new UnusedOtpService(),
            new PhoneLinkTicketService(db, Options.Create(new OtpOptions())),
            new ListLogger<AuthService>());

        var loginToken = await auth.Login(new LoginRequest
        {
            Phone = TestPhone,
            Password = password
        });

        Assert.False(string.IsNullOrWhiteSpace(loginToken));
        Assert.Null(db.Users.Single().GoogleSubjectId);
    }

    [Fact]
    public async Task OtpSend_StillWorks_ForUserWithGoogleSubject()
    {
        var db = CreateDb();
        var user = SeedGoogleUser(db, email: "otp-google@example.com", phoneVerified: false);
        user.Phone = TestPhone;
        user.NormalizedPhone = TestPhone;
        await db.SaveChangesAsync();

        var sms = new RecordingSmsSender();
        var otp = new OtpService(
            db,
            Options.Create(new OtpOptions
            {
                Enabled = true,
                Length = 6,
                ExpirationMinutes = 2,
                ResendCooldownSeconds = 0,
                MaxAttempts = 5,
                MaxSendsPerHour = 10
            }),
            sms,
            Options.Create(new SmsOptions { Enabled = true, Provider = SmsOptions.ProviderMock }),
            new ListLogger<OtpService>());

        await otp.SendAsync(OtpPurposes.LinkPhone, "09121234567", user.Id);

        Assert.Equal(1, sms.SendCount);
        Assert.Equal(1, db.OtpChallenges.Count());
        Assert.Equal(GoogleSub, db.Users.Single().GoogleSubjectId);
    }

    [Fact]
    public async Task LinkPhone_MergesGoogleStub_IntoExistingPasswordAccount_AfterOtp()
    {
        var db = CreateDb();
        var jwt = CreateJwt();
        const string password = "ExistingPass123!";
        var passwordHash = BCryptLib.HashPassword(password);

        var passwordUser = new UserEntity
        {
            Id = Guid.NewGuid(),
            Email = "password-owner@example.com",
            Name = "Password Owner",
            PasswordHash = passwordHash,
            Phone = TestPhone,
            NormalizedPhone = TestPhone,
            // A legacy/incomplete registration may own the unique phone while
            // this flag is false. The fresh link OTP proves ownership.
            PhoneVerified = false,
            PhoneVerifiedAt = null,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        db.Users.Add(passwordUser);

        var googleStub = SeedGoogleUser(db, email: GoogleEmail, phoneVerified: false);
        await db.SaveChangesAsync();

        var otpOptions = Options.Create(new OtpOptions
        {
            Enabled = true,
            Length = 6,
            ExpirationMinutes = 5,
            ResendCooldownSeconds = 0,
            MaxAttempts = 5,
            MaxSendsPerHour = 10,
            LinkTicketMinutes = 15
        });
        var sms = new CapturingSmsSender();
        var otp = new OtpService(
            db,
            otpOptions,
            sms,
            Options.Create(new SmsOptions { Enabled = true, Provider = SmsOptions.ProviderMock }),
            new ListLogger<OtpService>());
        var linkTickets = new PhoneLinkTicketService(db, otpOptions);
        var auth = new AuthService(
            db,
            jwt,
            otp,
            linkTickets,
            new ListLogger<AuthService>());

        var linkToken = await linkTickets.IssueAsync(googleStub.Id);

        await auth.SendOtpForPurposeAsync(
            OtpPurposes.LinkPhone,
            "09121234567",
            authenticatedUserId: null,
            linkToken);

        Assert.False(string.IsNullOrWhiteSpace(sms.LastCode));
        Assert.Null(db.Users.Single(x => x.Id == googleStub.Id).NormalizedPhone);

        var token = await auth.CompletePhoneLinkAsync(
            linkToken,
            sms.LastCode!,
            "09121234567");

        Assert.False(string.IsNullOrWhiteSpace(token));
        Assert.Equal(1, db.Users.Count(x => x.IsActive));
        var merged = Assert.Single(db.Users.Where(x => x.IsActive));
        Assert.Equal(passwordUser.Id, merged.Id);
        Assert.Equal(GoogleSub, merged.GoogleSubjectId);
        Assert.Equal(passwordHash, merged.PasswordHash);
        Assert.Equal(TestPhone, merged.NormalizedPhone);
        Assert.True(merged.PhoneVerified);

        var loginToken = await auth.Login(new LoginRequest
        {
            Phone = TestPhone,
            Password = password
        });
        Assert.False(string.IsNullOrWhiteSpace(loginToken));
    }

    [Fact]
    public async Task LinkPhone_SendOtp_StillRejectsPhoneOwnedByAnotherGoogleAccount()
    {
        var db = CreateDb();
        var jwt = CreateJwt();

        db.Users.Add(new UserEntity
        {
            Id = Guid.NewGuid(),
            Email = "other-google@example.com",
            Name = "Other Google",
            PasswordHash = "hash",
            GoogleSubjectId = "other-google-sub",
            Phone = TestPhone,
            NormalizedPhone = TestPhone,
            PhoneVerified = true,
            PhoneVerifiedAt = DateTime.UtcNow,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        });
        var googleStub = SeedGoogleUser(db, email: GoogleEmail, phoneVerified: false);
        await db.SaveChangesAsync();

        var otpOptions = Options.Create(new OtpOptions
        {
            Enabled = true,
            Length = 6,
            ExpirationMinutes = 5,
            ResendCooldownSeconds = 0,
            MaxAttempts = 5,
            MaxSendsPerHour = 10,
            LinkTicketMinutes = 15
        });
        var auth = new AuthService(
            db,
            jwt,
            new UnusedOtpService(),
            new PhoneLinkTicketService(db, otpOptions),
            new ListLogger<AuthService>());

        var linkToken = await new PhoneLinkTicketService(db, otpOptions)
            .IssueAsync(googleStub.Id);

        await Assert.ThrowsAsync<PhoneInUseException>(() =>
            auth.SendOtpForPurposeAsync(
                OtpPurposes.LinkPhone,
                "09121234567",
                authenticatedUserId: null,
                linkToken));
    }



    [Fact]
    public void Jwt_IsIssuedByExistingJwtService()
    {
        var parameter = typeof(GoogleAuthService)
            .GetConstructors()
            .Single()
            .GetParameters()
            .Select(p => p.ParameterType);

        Assert.Contains(typeof(JwtService), parameter);
        Assert.Contains(typeof(IGoogleIdTokenValidator), parameter);
        Assert.DoesNotContain(parameter, t => t.Name.Contains("GoogleToken", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void IdentityParser_ReadsSubEmailAndVerified()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("sub", GoogleSub),
            new Claim(ClaimTypes.Email, GoogleEmail),
            new Claim("email_verified", "true"),
            new Claim("name", "Ada")
        ], "Google"));

        Assert.True(GoogleIdentityParser.TryCreate(principal, out var identity));
        Assert.Equal(GoogleSub, identity!.Subject);
        Assert.Equal(GoogleEmail, identity.Email);
        Assert.True(identity.EmailVerified);
        Assert.Equal("Ada", identity.Name);
    }

    [Fact]
    public void FrontendRedirect_RejectsUnsafeUrls()
    {
        Assert.False(GoogleAuthHttpResponse.TryCreateSafeFrontendRedirect(
            "javascript:alert(1)", "token", out _));
        Assert.False(GoogleAuthHttpResponse.TryCreateSafeFrontendRedirect(
            "/relative", "token", out _));
        Assert.True(GoogleAuthHttpResponse.TryCreateSafeFrontendRedirect(
            "https://app.example.com/auth/callback",
            "abc.def.ghi",
            out var location));
        Assert.StartsWith("https://app.example.com/auth/callback#token=", location, StringComparison.Ordinal);
        Assert.DoesNotContain(SecretCanary, location, StringComparison.Ordinal);
    }

    private static AuthController CreateController(bool enabled)
    {
        var controller = new AuthController(
            auth: null!,
            googleAuth: new UnusedGoogleAuthService(),
            tokenRevocation: new UnusedTokenRevocation(),
            google: Options.Create(new GoogleAuthenticationOptions
            {
                Enabled = enabled,
                ClientId = enabled ? "test-client-id" : "",
                ClientSecret = enabled ? SecretCanary : "",
                CallbackPath = "/api/auth/google/callback"
            }),
            otpOptions: Options.Create(new OtpOptions()),
            smsOptions: Options.Create(new SmsOptions()),
            environment: new StubWebHostEnvironment("Development"),
            logger: new ListLogger<AuthController>());

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };
        return controller;
    }

    private static UserEntity SeedGoogleUser(
        GatewayDbContext db,
        string email = GoogleEmail,
        DateTime? lastLogin = null,
        bool phoneVerified = false)
    {
        var user = new UserEntity
        {
            Id = Guid.NewGuid(),
            Email = email,
            Name = "Google User",
            PasswordHash = "hash",
            GoogleSubjectId = GoogleSub,
            PhoneVerified = phoneVerified,
            PhoneVerifiedAt = phoneVerified ? DateTime.UtcNow : null,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            LastLogin = lastLogin
        };
        db.Users.Add(user);
        return user;
    }

    private static GoogleIdentity VerifiedIdentity(string? name = "Ada") =>
        new()
        {
            Subject = GoogleSub,
            Email = GoogleEmail,
            EmailVerified = true,
            Name = name
        };

    private static (GoogleAuthService Service, GatewayDbContext Db, JwtService Jwt) CreateService(
        bool otpEnabled = false)
    {
        var (service, db, jwt, _) = CreateServiceWithLogger(otpEnabled);
        return (service, db, jwt);
    }

    private static (
        GoogleAuthService Service,
        GatewayDbContext Db,
        JwtService Jwt,
        ListLogger<GoogleAuthService> Logger) CreateServiceWithLogger(bool otpEnabled = false)
    {
        var db = CreateDb();
        var jwt = CreateJwt();
        var logger = new ListLogger<GoogleAuthService>();
        var otpOptions = Options.Create(new OtpOptions
        {
            Enabled = otpEnabled,
            LinkTicketMinutes = 15
        });
        var service = new GoogleAuthService(
            db,
            jwt,
            new StubIdTokenValidator(VerifiedIdentity()),
            new PhoneLinkTicketService(db, otpOptions),
            otpOptions,
            logger);
        return (service, db, jwt, logger);
    }

    private static GatewayDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<GatewayDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new GatewayDbContext(options);
    }

    private static JwtService CreateJwt()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "test-gateway-signing-key-that-is-long-enough!",
                ["Jwt:Issuer"] = "DataPdAI.Gateway",
                ["Jwt:Audience"] = "DataPdAI.Gateway.Admin",
                ["Jwt:DurationInMinutes"] = "15"
            })
            .Build();
        return new JwtService(configuration);
    }

    private sealed class UnusedOtpService : IOtpService
    {
        public Task<OtpDispatch> SendAsync(
            string purpose,
            string destination,
            Guid? userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(EstimateDispatch());

        public OtpDispatch EstimateDispatch() =>
            new(DateTime.UtcNow.AddMinutes(2), DateTime.UtcNow.AddMinutes(1));

        public Task VerifyAsync(
            string purpose,
            string destination,
            string code,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class UnusedGoogleAuthService : IGoogleAuthService
    {
        public Task<GoogleSignInResult> SignInAsync(
            GoogleIdentity identity,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(GoogleSignInResult.Fail("unused", 500));

        public Task<GoogleSignInResult> SignInWithIdTokenAsync(
            string idToken,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(GoogleSignInResult.Fail("unused", 500));
    }

    private sealed class UnusedTokenRevocation : ITokenRevocationService
    {
        public Task RevokeAsync(
            string jti,
            Guid? userId,
            DateTime expiresAtUtc,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> IsRevokedAsync(string jti, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }

    private sealed class StubIdTokenValidator : IGoogleIdTokenValidator
    {
        private readonly GoogleIdentity _identity;

        public StubIdTokenValidator(GoogleIdentity identity) => _identity = identity;

        public string? LastToken { get; private set; }

        public Task<GoogleIdentity> ValidateAsync(string idToken, CancellationToken cancellationToken = default)
        {
            LastToken = idToken;
            return Task.FromResult(_identity);
        }
    }

    private sealed class RecordingSmsSender : ISmsSender
    {
        public int SendCount { get; private set; }

        public Task SendOtpAsync(string phoneNumber, string otpCode, CancellationToken cancellationToken = default)
        {
            SendCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class CapturingSmsSender : ISmsSender
    {
        public string? LastCode { get; private set; }

        public Task SendOtpAsync(string phoneNumber, string otpCode, CancellationToken cancellationToken = default)
        {
            LastCode = otpCode;
            return Task.CompletedTask;
        }
    }

    private sealed class StubWebHostEnvironment : IWebHostEnvironment
    {
        public StubWebHostEnvironment(string environmentName) => EnvironmentName = environmentName;

        public string EnvironmentName { get; set; }
        public string ApplicationName { get; set; } = "DataPdAI.Gateway.Tests";
        public string WebRootPath { get; set; } = ".";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
        }

        private sealed class NullScope : IDisposable
        {
            public static readonly NullScope Instance = new();
            public void Dispose() { }
        }
    }
}
