using DataPdAI.Gateway.Middleware;

namespace DataPdAI.Gateway.Tests;

public sealed class ModelAuthorizationTests
{
    [Fact]
    public void ExactMatch_IsAllowed()
    {
        Assert.True(ModelAuthorizationMiddleware.IsModelAllowed(
            ["Qwen/Qwen2.5-3B-Instruct-AWQ"],
            "Qwen/Qwen2.5-3B-Instruct-AWQ"));
    }

    [Fact]
    public void DifferentCasing_IsAllowed()
    {
        Assert.True(ModelAuthorizationMiddleware.IsModelAllowed(
            ["Qwen/Qwen2.5-3B-Instruct-AWQ"],
            "qwen/qwen2.5-3b-instruct-awq"));

        Assert.True(ModelAuthorizationMiddleware.IsModelAllowed(
            ["qwen/Qwen2.5-3B-Instruct"],
            "Qwen/Qwen2.5-3B-Instruct"));
    }

    [Fact]
    public void DisallowedModel_IsRejected()
    {
        Assert.False(ModelAuthorizationMiddleware.IsModelAllowed(
            ["Qwen/Qwen2.5-3B-Instruct-AWQ"],
            "other-model"));
    }

    [Fact]
    public void MultipleAllowedModels_MatchAny()
    {
        var allowed = new[]
        {
            "Qwen/Qwen2.5-3B-Instruct-AWQ",
            "Qwen/Qwen3-4B-AWQ"
        };

        Assert.True(ModelAuthorizationMiddleware.IsModelAllowed(allowed, "qwen/qwen3-4b-awq"));
        Assert.True(ModelAuthorizationMiddleware.IsModelAllowed(allowed, "Qwen/Qwen2.5-3B-Instruct-AWQ"));
        Assert.False(ModelAuthorizationMiddleware.IsModelAllowed(allowed, "gpt-4"));
    }

    [Fact]
    public void EmptyAllowedList_DeniesAll()
    {
        Assert.False(ModelAuthorizationMiddleware.IsModelAllowed(
            Array.Empty<string>(),
            "Qwen/Qwen2.5-3B-Instruct-AWQ"));
    }

    [Fact]
    public void MissingRequestedModel_IsRejected()
    {
        Assert.False(ModelAuthorizationMiddleware.IsModelAllowed(
            ["Qwen/Qwen2.5-3B-Instruct-AWQ"],
            null));
        Assert.False(ModelAuthorizationMiddleware.IsModelAllowed(
            ["Qwen/Qwen2.5-3B-Instruct-AWQ"],
            "  "));
    }
}
