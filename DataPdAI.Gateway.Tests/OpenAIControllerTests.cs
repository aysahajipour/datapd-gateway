using DataPdAI.Gateway.Controllers;
using DataPdAI.Gateway.Exceptions;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

namespace DataPdAI.Gateway.Tests;

public sealed class OpenAIControllerTests
{
    [Fact]
    public async Task ChatCompletions_QueueCapacityExceeded_Returns429()
    {
        var controller = CreateController(new ThrowingGatewayService(new QueueCapacityExceededException()));
        var result = await controller.ChatCompletions(
            new OpenAIChatRequest
            {
                Model = "test-model",
                Messages = [new OpenAIChatMessage { Role = "user", Content = "hi" }]
            },
            CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status429TooManyRequests, objectResult.StatusCode);
        var payload = Assert.IsType<OpenAIErrorResponse>(objectResult.Value);
        Assert.Equal("queue_capacity_exceeded", payload.Error.Code);
        Assert.Equal("rate_limit_error", payload.Error.Type);
    }

    private static OpenAIController CreateController(IGatewayService gateway)
    {
        var controller = new OpenAIController(
            gateway,
            NullLogger<OpenAIController>.Instance,
            new NoopStreamProcessor());

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };

        return controller;
    }

    private sealed class ThrowingGatewayService(Exception exception) : IGatewayService
    {
        public Task<HttpResponseMessage> ForwardAsync(
            HttpContext context,
            CancellationToken cancellationToken = default) =>
            Task.FromException<HttpResponseMessage>(exception);
    }

    private sealed class NoopStreamProcessor : IStreamProcessor
    {
        public Task ProcessAsync(
            Stream upstream,
            Stream response,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}
