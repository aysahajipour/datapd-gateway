using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Middleware;
using DataPdAI.Gateway.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Tests;

public sealed class ApiKeyAuthenticationMiddlewareTests
{
    [Fact]
    public async Task User_jwt_and_service_key_are_both_preserved()
    {
        var context = CreateContext("/v1/chat/completions", "Bearer user.jwt.signature",
            new FakeApiKeyStore(new ApiKey { Name = "chatbot", Enabled = true }));
        context.Request.Headers["X-API-Key"] = "valid-key";
        var ran = false;
        await CreateMiddleware(_ => {ran = true; return Task.CompletedTask;}).InvokeAsync(context);
        Assert.True(ran);
        Assert.Equal("Bearer user.jwt.signature",context.Request.Headers.Authorization.ToString());
    }
    [Fact]
    public async Task MissingApiKey_OnInference_Returns401()
    {
        var context = CreateContext("/v1/chat/completions");
        var ranNext = false;
        var middleware = CreateMiddleware(_ =>
        {
            ranNext = true;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(context);

        Assert.False(ranNext);
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvalidApiKey_Returns401()
    {
        var context = CreateContext("/v1/chat/completions", authorization: "Bearer invalid-key");
        var middleware = CreateMiddleware(_ => Task.CompletedTask);
        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task ValidApiKey_CallsNext()
    {
        var context = CreateContext(
            "/v1/chat/completions",
            authorization: "Bearer valid-key",
            store: new FakeApiKeyStore(new ApiKey { Name = "chatbot", Enabled = true }));

        var ranNext = false;
        var middleware = CreateMiddleware(_ =>
        {
            ranNext = true;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(context);

        Assert.True(ranNext);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Fact]
    public async Task HealthEndpoint_BypassesApiKey()
    {
        var context = CreateContext("/health/live");
        var ranNext = false;
        var middleware = CreateMiddleware(_ =>
        {
            ranNext = true;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(context);

        Assert.True(ranNext);
    }

    private static DefaultHttpContext CreateContext(
        string path,
        string? authorization = null,
        IApiKeyStore? store = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IApiKeyStore>(store ?? new FakeApiKeyStore(null));

        var context = new DefaultHttpContext
        {
            RequestServices = services.BuildServiceProvider()
        };
        context.Response.Body = new MemoryStream();
        context.Request.Path = path;
        context.Request.Method = "POST";
        if (!string.IsNullOrWhiteSpace(authorization))
            context.Request.Headers.Authorization = authorization;
        return context;
    }

    private static ApiKeyAuthenticationMiddleware CreateMiddleware(RequestDelegate next) =>
        new(
            next,
            Options.Create(new ApiKeyOptions { Enabled = true }),
            NullLogger<ApiKeyAuthenticationMiddleware>.Instance);

    private sealed class FakeApiKeyStore : IApiKeyStore
    {
        private readonly ApiKey? _key;

        public FakeApiKeyStore(ApiKey? key) => _key = key;

        public Task<ApiKey?> GetAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(_key);

        public Task<IReadOnlyList<ApiKey>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ApiKey>>(Array.Empty<ApiKey>());

        public Task AddAsync(ApiKey apiKey, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task UpdateAsync(ApiKey apiKey, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
