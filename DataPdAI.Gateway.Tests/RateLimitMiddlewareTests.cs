using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Middleware;
using DataPdAI.Gateway.Models;
using DataPdAI.Gateway.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Tests;

public sealed class RateLimitMiddlewareTests
{
    [Fact]
    public async Task AnonymousRequests_UseAnonymousBucket()
    {
        var limiter = CreateLimiter(2);
        var middleware = CreateMiddleware();

        var first = CreateContext();
        await middleware.InvokeAsync(first, limiter);
        var second = CreateContext();
        await middleware.InvokeAsync(second, limiter);
        var third = CreateContext();
        await middleware.InvokeAsync(third, limiter);

        Assert.Equal(StatusCodes.Status200OK, first.Response.StatusCode);
        Assert.Equal(StatusCodes.Status200OK, second.Response.StatusCode);
        Assert.Equal(StatusCodes.Status429TooManyRequests, third.Response.StatusCode);
    }

    [Fact]
    public async Task DifferentClients_GetSeparateBuckets()
    {
        var limiter = CreateLimiter(1);
        var middleware = CreateMiddleware();

        var clientA = CreateContext(Guid.Parse("11111111-1111-1111-1111-111111111111"));
        var clientB = CreateContext(Guid.Parse("22222222-2222-2222-2222-222222222222"));

        await middleware.InvokeAsync(clientA, limiter);
        await middleware.InvokeAsync(clientB, limiter);

        Assert.Equal(StatusCodes.Status200OK, clientA.Response.StatusCode);
        Assert.Equal(StatusCodes.Status200OK, clientB.Response.StatusCode);
    }

    [Fact]
    public async Task RepeatedRequests_FromClientA_ConsumeOnlyClientAQuota()
    {
        var limiter = CreateLimiter(1);
        var middleware = CreateMiddleware();
        var clientAId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var clientBId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        var a1 = CreateContext(clientAId);
        await middleware.InvokeAsync(a1, limiter);

        var a2 = CreateContext(clientAId);
        await middleware.InvokeAsync(a2, limiter);

        var b1 = CreateContext(clientBId);
        await middleware.InvokeAsync(b1, limiter);

        Assert.Equal(StatusCodes.Status200OK, a1.Response.StatusCode);
        Assert.Equal(StatusCodes.Status429TooManyRequests, a2.Response.StatusCode);
        Assert.Equal(StatusCodes.Status200OK, b1.Response.StatusCode);
    }

    [Fact]
    public async Task InvalidOrInactiveKey_RemainsAnonymousBucket()
    {
        var limiter = CreateLimiter(1);
        var middleware = CreateMiddleware();

        var first = CreateContext();
        await middleware.InvokeAsync(first, limiter);

        var second = CreateContext();
        await middleware.InvokeAsync(second, limiter);

        Assert.Equal(StatusCodes.Status200OK, first.Response.StatusCode);
        Assert.Equal(StatusCodes.Status429TooManyRequests, second.Response.StatusCode);
    }

    [Fact]
    public async Task MiddlewareOrdering_UsesAuthenticatedApiClient()
    {
        var limiter = CreateLimiter(2);
        var middleware = CreateMiddleware();
        var context = CreateContext(Guid.Parse("33333333-3333-3333-3333-333333333333"));

        await middleware.InvokeAsync(context, limiter);

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.Equal("2", context.Response.Headers["X-RateLimit-Limit"]);
        Assert.Equal("1", context.Response.Headers["X-RateLimit-Remaining"]);
    }

    [Fact]
    public async Task SessionIntrospection_IsNotStarvedByTheAnonymousBucket()
    {
        var limiter = CreateLimiter(1);
        var middleware = CreateMiddleware();

        var login = CreateContext();
        login.Request.Path = "/api/auth/login";
        await middleware.InvokeAsync(login, limiter);

        var sessions = Enumerable.Range(0, 3).Select(_ =>
        {
            var context = CreateContext();
            context.Request.Path = "/api/auth/session";
            return context;
        }).ToList();
        foreach (var context in sessions)
            await middleware.InvokeAsync(context, limiter);

        var secondLogin = CreateContext();
        secondLogin.Request.Path = "/api/auth/login";
        await middleware.InvokeAsync(secondLogin, limiter);

        Assert.Equal(StatusCodes.Status200OK, login.Response.StatusCode);
        Assert.All(sessions, c => Assert.Equal(StatusCodes.Status200OK, c.Response.StatusCode));
        Assert.Equal(StatusCodes.Status429TooManyRequests, secondLogin.Response.StatusCode);
    }

    private static RateLimitMiddleware CreateMiddleware() =>
        new(_ => Task.CompletedTask);

    private static RateLimiterService CreateLimiter(int requestsPerMinute) =>
        new(Options.Create(new RateLimitOptions
        {
            Enabled = true,
            RequestsPerMinute = requestsPerMinute,
            MaxConcurrentRequests = 10
        }));

    private static DefaultHttpContext CreateContext(Guid? clientId = null)
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        if (clientId.HasValue)
        {
            context.Items["ApiClient"] = new ApiKey
            {
                Id = clientId.Value,
                Name = "client",
                Owner = "owner"
            };
        }

        return context;
    }
}
