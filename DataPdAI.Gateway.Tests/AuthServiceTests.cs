using DataPdAI.Gateway.Contracts.Auth;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using DataPdAI.Gateway.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace DataPdAI.Gateway.Tests;

public sealed class AuthServiceTests
{
    [Fact]
    public async Task Register_HashesPassword_AndDoesNotStorePlaintext()
    {
        var db = CreateDb();
        var auth = new AuthService(db, CreateJwt());
        const string password = "StrongPass123";

        await auth.Register(new RegisterRequest
        {
            Email = "hash-check@example.com",
            Name = "Hash Check",
            Password = password
        });

        var user = Assert.Single(db.Users);
        Assert.False(string.Equals(user.PasswordHash, password, StringComparison.Ordinal));
        Assert.StartsWith("$2", user.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify(password, user.PasswordHash));
    }

    [Fact]
    public async Task Register_DuplicateEmail_Throws()
    {
        var db = CreateDb();
        var auth = new AuthService(db, CreateJwt());
        var request = new RegisterRequest
        {
            Email = "dup@example.com",
            Name = "Dup",
            Password = "StrongPass123"
        };

        await auth.Register(request);

        await Assert.ThrowsAsync<InvalidOperationException>(() => auth.Register(request));
        Assert.Equal(1, db.Users.Count());
    }

    [Fact]
    public async Task Login_WrongPassword_ThrowsUnauthorized()
    {
        var db = CreateDb();
        var auth = new AuthService(db, CreateJwt());
        await auth.Register(new RegisterRequest
        {
            Email = "login@example.com",
            Name = "Login",
            Password = "StrongPass123"
        });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            auth.Login(new LoginRequest
            {
                Email = "login@example.com",
                Password = "WrongPass123"
            }));
    }

    [Fact]
    public async Task Login_UnknownEmail_ThrowsUnauthorized()
    {
        var db = CreateDb();
        var auth = new AuthService(db, CreateJwt());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            auth.Login(new LoginRequest
            {
                Email = "missing@example.com",
                Password = "StrongPass123"
            }));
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
                ["Jwt:Audience"] = "DataPdAI.Client",
                ["Jwt:DurationInMinutes"] = "60"
            })
            .Build();
        return new JwtService(configuration);
    }
}
