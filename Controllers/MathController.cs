using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DataPdAI.Gateway.Controllers;

/// <summary>Authenticated, bounded proxy for the isolated symbolic math engine.</summary>
[Authorize]
[ApiController]
[Route("api/math")]
public sealed class MathController(IHttpClientFactory clients) : ControllerBase
{
    [HttpPost("calculate")]
    public async Task<IActionResult> Calculate([FromBody] JsonElement request, CancellationToken cancellationToken)
    {
        if (request.ValueKind != JsonValueKind.Object)
            return BadRequest(new { code = "object_required" });

        var raw = request.GetRawText();
        if (raw.Length is < 2 or > 4096)
            return BadRequest(new { code = "input_limit" });

        try
        {
            using var content = new StringContent(raw, Encoding.UTF8, "application/json");
            using var upstream = await clients.CreateClient("MathEngine")
                .PostAsync("calculate", content, cancellationToken);
            var body = await upstream.Content.ReadAsStringAsync(cancellationToken);
            return new ContentResult
            {
                StatusCode = (int)upstream.StatusCode,
                ContentType = "application/json; charset=utf-8",
                Content = body,
            };
        }
        catch (HttpRequestException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { code = "math_unavailable" });
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { code = "math_timeout" });
        }
    }
}
