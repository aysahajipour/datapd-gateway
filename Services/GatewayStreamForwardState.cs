using System.Diagnostics;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

/// <summary>
/// Stashed on HttpContext when the upstream response is SSE so usage can be
/// recorded after incremental copy, without buffering the completion.
/// </summary>
public sealed class GatewayStreamForwardState
{
    public const string ItemKey = "Gateway.StreamForward";

    public string Model { get; init; } = string.Empty;

    public string Node { get; init; } = string.Empty;

    public string Endpoint { get; init; } = string.Empty;

    public string RequestId { get; init; } = string.Empty;

    public string ClientName { get; init; } = string.Empty;

    public Action? OnCompleted { get; init; }

    public int StatusCode { get; init; }

    public Stopwatch Stopwatch { get; init; } = Stopwatch.StartNew();
}
