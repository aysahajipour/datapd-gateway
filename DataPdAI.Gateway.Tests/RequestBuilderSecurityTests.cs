using System.Text;
using System.Text.Json;
using DataPdAI.Gateway.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace DataPdAI.Gateway.Tests;

public sealed class RequestBuilderSecurityTests
{
    [Fact]
    public void ShouldForwardClientHeader_BlocksAuthCredentials()
    {
        Assert.False(RequestBuilder.ShouldForwardClientHeader("Authorization"));
        Assert.False(RequestBuilder.ShouldForwardClientHeader("authorization"));
        Assert.False(RequestBuilder.ShouldForwardClientHeader("X-API-Key"));
        Assert.False(RequestBuilder.ShouldForwardClientHeader("x-api-key"));
        Assert.False(RequestBuilder.ShouldForwardClientHeader("Api-Key"));
        Assert.False(RequestBuilder.ShouldForwardClientHeader("Cookie"));
        Assert.False(RequestBuilder.ShouldForwardClientHeader("Proxy-Authorization"));
    }

    [Fact]
    public void ShouldForwardClientHeader_AllowsSafeHeaders()
    {
        Assert.True(RequestBuilder.ShouldForwardClientHeader("X-Request-Id"));
        Assert.True(RequestBuilder.ShouldForwardClientHeader("User-Agent"));
        Assert.True(RequestBuilder.ShouldForwardClientHeader("OpenAI-Organization"));
    }

    [Fact]
    public async Task BuildAsync_DoesNotForwardClientAuthorizationOrApiKey()
    {
        var builder = new RequestBuilder(NullLogger<RequestBuilder>.Instance);
        var body = """{"model":"Qwen/Qwen2.5-3B-Instruct-AWQ","messages":[{"role":"user","content":"hi"}],"stream":false}""";
        var context = CreateHttpContext(body);
        context.Request.Headers.Authorization = "Bearer client-jwt-or-api-key-VALUE";
        context.Request.Headers["X-API-Key"] = "sk_live_fake_test_key_value";
        context.Request.Headers["X-Request-Id"] = "req-123";

        var upstream = await builder.BuildAsync(
            context,
            "http://127.0.0.1:8000",
            "Qwen/Qwen2.5-3B-Instruct-AWQ");

        Assert.False(upstream.Headers.Contains("Authorization"));
        Assert.Null(upstream.Headers.Authorization);
        Assert.False(upstream.Headers.Contains("X-API-Key"));
        Assert.False(upstream.Headers.Contains("x-api-key"));
        Assert.True(upstream.Headers.TryGetValues("X-Request-Id", out var ids));
        Assert.Equal("req-123", Assert.Single(ids));

        Assert.NotNull(upstream.Content);
        var forwardedBody = await upstream.Content!.ReadAsStringAsync();
        using var json = JsonDocument.Parse(forwardedBody);
        Assert.Equal(
            "Qwen/Qwen2.5-3B-Instruct-AWQ",
            json.RootElement.GetProperty("model").GetString());
        Assert.Equal(
            "hi",
            json.RootElement.GetProperty("messages")[0].GetProperty("content").GetString());
        Assert.False(json.RootElement.GetProperty("stream").GetBoolean());
        Assert.DoesNotContain("client-jwt-or-api-key-VALUE", forwardedBody, StringComparison.Ordinal);
        Assert.DoesNotContain("sk_live_fake_test_key_value", forwardedBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BuildAsync_PreservesStreamTrueFlagInBody()
    {
        var builder = new RequestBuilder(NullLogger<RequestBuilder>.Instance);
        var body = """{"model":"Qwen/Qwen2.5-3B-Instruct-AWQ","messages":[{"role":"user","content":"hi"}],"stream":true}""";
        var context = CreateHttpContext(body);

        var upstream = await builder.BuildAsync(
            context,
            "http://127.0.0.1:8000",
            "Qwen/Qwen2.5-3B-Instruct-AWQ");

        var forwardedBody = await upstream.Content!.ReadAsStringAsync();
        using var json = JsonDocument.Parse(forwardedBody);
        Assert.True(json.RootElement.GetProperty("stream").GetBoolean());
        Assert.Equal(
            "http://127.0.0.1:8000/v1/chat/completions",
            upstream.RequestUri!.ToString());
    }

    private static DefaultHttpContext CreateHttpContext(string jsonBody)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = "/v1/chat/completions";
        context.Request.ContentType = "application/json";
        var bytes = Encoding.UTF8.GetBytes(jsonBody);
        context.Request.Body = new MemoryStream(bytes);
        context.Request.ContentLength = bytes.Length;
        return context;
    }
}
