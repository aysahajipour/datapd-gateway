using System.Security.Claims;
using System.Text.Json;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Contracts.Auth;
using DataPdAI.Gateway.Controllers;
using DataPdAI.Gateway.Exceptions;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Services;
using DataPdAI.Gateway.Services.Sms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Tests;

/// <summary>GET/PATCH /api/auth/me — the account settings contract the frontend relies on.</summary>
public sealed class AccountProfileTests
{
    private const string AdminEmail = "owner@datapd.test";

    [Fact]
    public async Task Get_returns_the_stored_display_name_not_the_sign_in_identifier()
    {
        var h = Harness.Create();
        var user = h.SeedUser("9121234567", name: "سارا");
        h.SignInAs(user);

        var (status, body) = Read(await h.Controller.GetProfile(CancellationToken.None));

        Assert.Equal(200, status);
        Assert.Equal(user.Id, body.GetProperty("UserId").GetGuid());
        Assert.Equal("9121234567", body.GetProperty("Username").GetString());
        Assert.Equal("سارا", body.GetProperty("DisplayName").GetString());
        Assert.Equal("09121234567", body.GetProperty("Phone").GetString());
        Assert.True(body.GetProperty("PhoneVerified").GetBoolean());
    }

    [Fact]
    public async Task Patch_updates_display_name_when_username_is_unchanged()
    {
        var h = Harness.Create();
        var user = h.SeedUser("9121234567", name: "Old Name");
        h.SignInAs(user);

        var (status, body) = Read(await h.Controller.UpdateProfile(
            new UpdateProfileRequest { Username = "9121234567", DisplayName = "  New Name  " },
            CancellationToken.None));

        Assert.Equal(200, status);
        Assert.Equal("New Name", body.GetProperty("DisplayName").GetString());
        Assert.Equal("New Name", h.Reload(user).Name);
    }

    [Theory]
    [InlineData("09121234567")]
    [InlineData("+989121234567")]
    public async Task Patch_accepts_the_phone_identifier_in_any_normal_form(string username)
    {
        var h = Harness.Create();
        var user = h.SeedUser("9121234567");
        h.SignInAs(user);

        var (status, _) = Read(await h.Controller.UpdateProfile(
            new UpdateProfileRequest { Username = username, DisplayName = "Renamed" },
            CancellationToken.None));

        Assert.Equal(200, status);
        Assert.Equal("Renamed", h.Reload(user).Name);
    }

    [Fact]
    public async Task Patch_updates_email_normalized_to_lower_case()
    {
        var h = Harness.Create();
        var user = h.SeedUser("9121234567");
        h.SignInAs(user);

        var (status, body) = Read(await h.Controller.UpdateProfile(
            new UpdateProfileRequest { Email = "  New.Address@Example.COM " },
            CancellationToken.None));

        Assert.Equal(200, status);
        Assert.Equal("new.address@example.com", body.GetProperty("Email").GetString());
        Assert.Equal("new.address@example.com", h.Reload(user).Email);
        Assert.Equal("Test User", h.Reload(user).Name);
    }

    [Fact]
    public async Task Username_from_a_token_issued_before_an_email_change_is_still_accepted()
    {
        var h = Harness.Create();
        var user = h.SeedUser("9121234567", email: "old@example.com");
        h.SignInAs(user, tokenName: "old@example.com");

        await h.Controller.UpdateProfile(new UpdateProfileRequest { Email = "new@example.com" }, CancellationToken.None);
        var (status, _) = Read(await h.Controller.UpdateProfile(
            new UpdateProfileRequest { Username = "old@example.com", DisplayName = "After Email Change" },
            CancellationToken.None));

        Assert.Equal(200, status);
        Assert.Equal("After Email Change", h.Reload(user).Name);
    }

    [Theory]
    [InlineData(null, "x", null)]
    [InlineData(null, "   ", null)]
    [InlineData(null, "has\u0007bell", null)]
    [InlineData("someone-else", "Valid Name", null)]
    [InlineData(null, null, "not-an-email")]
    [InlineData(null, null, "two@@example.com")]
    [InlineData(null, null, "user@localhost")]
    [InlineData(null, null, "   ")]
    [InlineData(null, null, null)]
    public async Task Invalid_input_is_rejected_and_nothing_is_saved(string? username, string? displayName, string? email)
    {
        var h = Harness.Create();
        var user = h.SeedUser("9121234567", email: "keep@example.com", name: "Keep Name");
        h.SignInAs(user);

        var (status, body) = Read(await h.Controller.UpdateProfile(
            new UpdateProfileRequest { Username = username, DisplayName = displayName, Email = email },
            CancellationToken.None));

        Assert.Equal(400, status);
        Assert.Equal(AuthErrorCodes.InvalidRequest, body.GetProperty("code").GetString());
        var stored = h.Reload(user);
        Assert.Equal("Keep Name", stored.Name);
        Assert.Equal("keep@example.com", stored.Email);
    }

    [Fact]
    public async Task Overlong_display_name_and_email_are_rejected()
    {
        var h = Harness.Create();
        h.SignInAs(h.SeedUser("9121234567"));

        var (nameStatus, _) = Read(await h.Controller.UpdateProfile(
            new UpdateProfileRequest { DisplayName = new string('n', 65) }, CancellationToken.None));
        var (emailStatus, _) = Read(await h.Controller.UpdateProfile(
            new UpdateProfileRequest { Email = new string('e', 190) + "@example.com" }, CancellationToken.None));

        Assert.Equal(400, nameStatus);
        Assert.Equal(400, emailStatus);
    }

    [Fact]
    public async Task Missing_body_is_a_bad_request()
    {
        var h = Harness.Create();
        h.SignInAs(h.SeedUser("9121234567"));

        var (status, _) = Read(await h.Controller.UpdateProfile(null, CancellationToken.None));

        Assert.Equal(400, status);
    }

    [Theory]
    [InlineData(nameof(AuthController.GetProfile))]
    [InlineData(nameof(AuthController.UpdateProfile))]
    public void Profile_endpoints_require_authorization(string action)
    {
        var method = typeof(AuthController).GetMethod(action)!;

        Assert.NotEmpty(method.GetCustomAttributes(typeof(AuthorizeAttribute), false));
        Assert.Empty(method.GetCustomAttributes(typeof(AllowAnonymousAttribute), false));
    }

    [Fact]
    public async Task Requests_without_a_gateway_subject_are_unauthorized()
    {
        var h = Harness.Create();
        h.SeedUser("9121234567");

        var (getStatus, _) = Read(await h.Controller.GetProfile(CancellationToken.None));
        var (patchStatus, _) = Read(await h.Controller.UpdateProfile(
            new UpdateProfileRequest { DisplayName = "Nobody" }, CancellationToken.None));

        Assert.Equal(401, getStatus);
        Assert.Equal(401, patchStatus);
    }

    [Fact]
    public async Task Unknown_or_deactivated_accounts_are_unauthorized()
    {
        var h = Harness.Create();
        var inactive = h.SeedUser("9121234567", active: false);

        h.SignInAs(inactive);
        var (inactiveStatus, _) = Read(await h.Controller.UpdateProfile(
            new UpdateProfileRequest { DisplayName = "Revived" }, CancellationToken.None));
        h.SignInAs(new UserEntity { Id = Guid.NewGuid(), NormalizedPhone = "9350000000" });
        var (unknownStatus, _) = Read(await h.Controller.GetProfile(CancellationToken.None));

        Assert.Equal(401, inactiveStatus);
        Assert.Equal(401, unknownStatus);
        Assert.Equal("Test User", h.Reload(inactive).Name);
    }

    [Fact]
    public async Task A_user_can_only_change_their_own_account()
    {
        var h = Harness.Create();
        var alice = h.SeedUser("9121111111", email: "alice@example.com", name: "Alice");
        var bob = h.SeedUser("9122222222", email: "bob@example.com", name: "Bob");
        h.SignInAs(alice);

        var usingBobsUsername = Read(await h.Controller.UpdateProfile(
            new UpdateProfileRequest { Username = "bob@example.com", DisplayName = "Hijacked" },
            CancellationToken.None));
        var takingBobsEmail = Read(await h.Controller.UpdateProfile(
            new UpdateProfileRequest { Email = "BOB@example.com" },
            CancellationToken.None));
        var own = Read(await h.Controller.UpdateProfile(
            new UpdateProfileRequest { DisplayName = "Alice Renamed" },
            CancellationToken.None));

        Assert.Equal(400, usingBobsUsername.Status);
        Assert.Equal(409, takingBobsEmail.Status);
        Assert.Equal(AuthErrorCodes.EmailInUse, takingBobsEmail.Body.GetProperty("code").GetString());
        Assert.Equal(200, own.Status);
        Assert.Equal(alice.Id, own.Body.GetProperty("UserId").GetGuid());

        var storedBob = h.Reload(bob);
        Assert.Equal("Bob", storedBob.Name);
        Assert.Equal("bob@example.com", storedBob.Email);
        Assert.Equal("alice@example.com", h.Reload(alice).Email);
    }

    [Theory]
    [InlineData(AdminEmail)]
    [InlineData(SecurityOptions.SystemAdminEmail)]
    public async Task Admin_emails_cannot_be_claimed_through_profile_update(string email)
    {
        var h = Harness.Create();
        var user = h.SeedUser("9121234567");
        h.SignInAs(user);

        var (status, body) = Read(await h.Controller.UpdateProfile(
            new UpdateProfileRequest { Email = email.ToUpperInvariant() }, CancellationToken.None));

        Assert.Equal(409, status);
        Assert.Equal(AuthErrorCodes.EmailInUse, body.GetProperty("code").GetString());
        Assert.Null(h.Reload(user).Email);
    }

    private static (int Status, JsonElement Body) Read(IActionResult result)
    {
        var objectResult = Assert.IsAssignableFrom<ObjectResult>(result);
        var json = JsonSerializer.SerializeToElement(objectResult.Value);
        return (objectResult.StatusCode ?? 200, json);
    }

    private sealed class Harness
    {
        public required GatewayDbContext Db { get; init; }
        public required AuthController Controller { get; init; }

        public static Harness Create()
        {
            var db = new GatewayDbContext(new DbContextOptionsBuilder<GatewayDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options);
            var otpOptions = Options.Create(new OtpOptions { Enabled = true, Length = 6, ExpirationMinutes = 2, MaxAttempts = 5, MaxSendsPerHour = 10, LinkTicketMinutes = 15 });
            var smsOptions = Options.Create(new SmsOptions { Enabled = true, Provider = SmsOptions.ProviderMock });
            var otp = new OtpService(db, otpOptions, new MockSmsSender(), smsOptions, NullLogger<OtpService>.Instance);
            var jwt = new JwtService(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Jwt:Key"] = "test-gateway-signing-key-that-is-long-enough!",
                    [$"{SecurityOptions.SectionName}:AdminEmails:0"] = AdminEmail,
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

            return new Harness { Db = db, Controller = controller };
        }

        public UserEntity SeedUser(string phone, string? email = null, string name = "Test User", bool active = true)
        {
            var user = new UserEntity
            {
                Id = Guid.NewGuid(),
                Name = name,
                Email = email,
                PasswordHash = "unused",
                Phone = "0" + phone,
                NormalizedPhone = phone,
                PhoneVerified = true,
                PhoneVerifiedAt = DateTime.UtcNow,
                IsActive = active,
                CreatedAt = DateTime.UtcNow
            };
            Db.Users.Add(user);
            Db.SaveChanges();
            return user;
        }

        public void SignInAs(UserEntity user, string? tokenName = null)
        {
            Controller.ControllerContext.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, tokenName ?? JwtService.SignInIdentifier(user)),
            ], "Bearer"));
        }

        public UserEntity Reload(UserEntity user)
        {
            Db.ChangeTracker.Clear();
            return Db.Users.AsNoTracking().Single(x => x.Id == user.Id);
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
