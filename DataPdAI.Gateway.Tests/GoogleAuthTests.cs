using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Contracts.Auth;
using DataPdAI.Gateway.Controllers;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Tests;

public sealed class GoogleAuthTests
{
    private const string GoogleSub = "google-sub-123";
    private const string GoogleEmail = "google-user@example.com";
    private const string SecretCanary = "google-client-secret-should-never-appear";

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
        var user = SeedGoogleUser(db, lastLogin: DateTime.UtcNow.AddDays(-2));
        await db.SaveChangesAsync();

        var result = await service.SignInAsync(VerifiedIdentity());

        Assert.True(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.Token));
        Assert.Equal(1, db.Users.Count());

        var refreshed = await db.Users.AsNoTracking().SingleAsync();
        Assert.Equal(user.Id, refreshed.Id);
        Assert.NotNull(refreshed.LastLogin);
        Assert.True(refreshed.LastLogin > DateTime.UtcNow.AddMinutes(-1));

        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(result.Token);
        var expected = jwt.GenerateToken(user);
        var expectedJwt = new JwtSecurityTokenHandler().ReadJwtToken(expected);
        Assert.Equal(expectedJwt.Subject is { Length: > 0 } ? expectedJwt.Subject : expectedJwt.Claims.First(c => c.Type.Contains("nameidentifier", StringComparison.OrdinalIgnoreCase)).Value,
            parsed.Subject is { Length: > 0 } ? parsed.Subject : parsed.Claims.First(c => c.Type.Contains("nameidentifier", StringComparison.OrdinalIgnoreCase)).Value);
        Assert.Contains(parsed.Claims, c => c.Type.Contains("email", StringComparison.OrdinalIgnoreCase) && c.Value == GoogleEmail);
    }

    [Fact]
    public async Task SignIn_UnknownGoogleUser_CreatesUser()
    {
        var (service, db, _) = CreateService();

        var result = await service.SignInAsync(VerifiedIdentity(name: "Ada Lovelace"));

        Assert.True(result.Success);
        var user = Assert.Single(db.Users);
        Assert.Equal(GoogleSub, user.GoogleSubjectId);
        Assert.Equal(GoogleEmail, user.Email);
        Assert.Equal("Ada Lovelace", user.Name);
        Assert.False(string.IsNullOrWhiteSpace(user.PasswordHash));
        Assert.NotEqual("Ada Lovelace", user.PasswordHash);
        Assert.NotNull(user.LastLogin);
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
        SeedGoogleUser(db);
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
    public async Task EmailPasswordLogin_StillWorks_WhenGoogleSubjectIsNull()
    {
        var db = CreateDb();
        var jwt = CreateJwt();
        var auth = new AuthService(db, jwt);
        const string password = "TestPass123";

        var token = await auth.Register(new RegisterRequest
        {
            Email = "password@example.com",
            Name = "Password User",
            Password = password
        });

        Assert.False(string.IsNullOrWhiteSpace(token));

        var loginToken = await auth.Login(new LoginRequest
        {
            Email = "password@example.com",
            Password = password
        });

        Assert.False(string.IsNullOrWhiteSpace(loginToken));
        Assert.Null(db.Users.Single().GoogleSubjectId);
    }

    [Fact]
    public async Task OtpRequest_StillWorks_ForUserWithGoogleSubject()
    {
        var db = CreateDb();
        var user = SeedGoogleUser(db, email: "otp-google@example.com");
        user.PhoneNumber = "09121234567";
        await db.SaveChangesAsync();

        var delivery = new RecordingDelivery();
        var otp = new OtpService(
            db,
            delivery,
            CreateJwt(),
            Options.Create(new OtpOptions
            {
                Length = 6,
                ExpirationMinutes = 2,
                ResendCooldownSeconds = 0,
                MaxAttempts = 5,
                DailyLimitPerPhone = 10,
                DeliveryProvider = "Development"
            }),
            new ListLogger<OtpService>());

        var result = await otp.RequestAsync("09121234567");

        Assert.True(result.Success);
        Assert.Equal(OtpService.GenericRequestMessage, result.Message);
        Assert.Equal(1, delivery.SendCount);
        Assert.Equal(1, db.OtpCodes.Count());
        Assert.Equal(GoogleSub, db.Users.Single().GoogleSubjectId);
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
            otp: new UnusedOtpService(),
            googleAuth: new UnusedGoogleAuthService(),
            google: Options.Create(new GoogleAuthenticationOptions
            {
                Enabled = enabled,
                ClientId = enabled ? "test-client-id" : "",
                ClientSecret = enabled ? SecretCanary : "",
                CallbackPath = "/api/auth/google/callback"
            }));

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };
        return controller;
    }

    private static UserEntity SeedGoogleUser(
        GatewayDbContext db,
        string email = GoogleEmail,
        DateTime? lastLogin = null)
    {
        var user = new UserEntity
        {
            Id = Guid.NewGuid(),
            Email = email,
            Name = "Google User",
            PasswordHash = "hash",
            GoogleSubjectId = GoogleSub,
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

    private static (GoogleAuthService Service, GatewayDbContext Db, JwtService Jwt) CreateService()
    {
        var (service, db, jwt, _) = CreateServiceWithLogger();
        return (service, db, jwt);
    }

    private static (GoogleAuthService Service, GatewayDbContext Db, JwtService Jwt, ListLogger<GoogleAuthService> Logger) CreateServiceWithLogger()
    {
        var db = CreateDb();
        var jwt = CreateJwt();
        var logger = new ListLogger<GoogleAuthService>();
        var service = new GoogleAuthService(db, jwt, logger);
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
        public Task<OtpRequestResult> RequestAsync(string phoneNumber, CancellationToken cancellationToken = default) =>
            Task.FromResult(OtpRequestResult.Fail("unused", 500));

        public Task<OtpVerifyResult> VerifyAsync(string phoneNumber, string code, CancellationToken cancellationToken = default) =>
            Task.FromResult(OtpVerifyResult.Fail("unused", 500));
    }

    private sealed class UnusedGoogleAuthService : IGoogleAuthService
    {
        public Task<GoogleSignInResult> SignInAsync(GoogleIdentity identity, CancellationToken cancellationToken = default) =>
            Task.FromResult(GoogleSignInResult.Fail("unused", 500));
    }

    private sealed class RecordingDelivery : IOtpDeliveryService
    {
        public int SendCount { get; private set; }

        public Task SendAsync(string phoneNumber, string code, CancellationToken cancellationToken = default)
        {
            SendCount++;
            return Task.CompletedTask;
        }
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
