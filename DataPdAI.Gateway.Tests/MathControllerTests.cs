using System.Net;
using System.Text.Json;
using DataPdAI.Gateway.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace DataPdAI.Gateway.Tests;

public sealed class MathControllerTests
{
    [Fact]
    public async Task Calculate_relays_a_valid_request_to_the_isolated_engine()
    {
        var handler = new StubHandler(HttpStatusCode.OK, "{\"status\":\"exact\",\"result\":{\"text\":\"14\"}}");
        var controller = new MathController(new StubFactory(handler));
        using var document = JsonDocument.Parse("{\"operation\":\"calculate\",\"expression\":\"2*(3+4)\"}");

        var result = await controller.Calculate(document.RootElement, CancellationToken.None);

        var content = Assert.IsType<ContentResult>(result);
        Assert.Equal(200, content.StatusCode);
        Assert.Equal("application/json; charset=utf-8", content.ContentType);
        Assert.Equal("/calculate", handler.Path);
        Assert.Contains("2*(3+4)", handler.Body);
    }

    [Fact]
    public async Task Calculate_rejects_non_object_input_without_contacting_engine()
    {
        var handler = new StubHandler(HttpStatusCode.OK, "{}");
        var controller = new MathController(new StubFactory(handler));
        using var document = JsonDocument.Parse("[]");

        var result = await controller.Calculate(document.RootElement, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Null(handler.Path);
    }

    private sealed class StubFactory(StubHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler) { BaseAddress = new Uri("http://math.test/") };
    }

    private sealed class StubHandler(HttpStatusCode status, string response) : HttpMessageHandler
    {
        public string? Path { get; private set; }
        public string Body { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Path = request.RequestUri?.AbsolutePath;
            Body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(response) };
        }
    }
}
