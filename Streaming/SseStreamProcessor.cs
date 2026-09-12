using System.Buffers;
using System.Text;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using DataPdAI.Gateway.Services;

namespace DataPdAI.Gateway.Streaming;

public sealed class SseStreamProcessor : IStreamProcessor
{
    private readonly ILogger<SseStreamProcessor> _logger;
    private readonly StreamMetrics _metrics;
    private readonly IStreamUsageExtractor _usageExtractor;
    private readonly IUsageQueue _usageQueue;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public SseStreamProcessor(
        ILogger<SseStreamProcessor> logger,
        StreamMetrics metrics,
        IStreamUsageExtractor usageExtractor,
        IUsageQueue usageQueue,
        IHttpContextAccessor httpContextAccessor)
    {
        _logger = logger;
        _metrics = metrics;
        _usageExtractor = usageExtractor;
        _usageQueue = usageQueue;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task ProcessAsync(
        Stream upstream,
        Stream response,
        CancellationToken cancellationToken)
    {
        _metrics.Started();

        var buffer = ArrayPool<byte>.Shared.Rent(16 * 1024);
        var leftover = new StringBuilder();
        var decoder = Encoding.UTF8.GetDecoder();
        var chars = new char[Encoding.UTF8.GetMaxCharCount(buffer.Length)];
        UsageTokenInfo? usage = null;
        long totalBytes = 0;
        var firstChunk = true;
        var sawDone = false;
        var completed = false;

        try
        {
            while (true)
            {
                var read = await upstream.ReadAsync(buffer, cancellationToken);
                if (read == 0)
                    break;

                if (firstChunk)
                {
                    _logger.LogInformation("First SSE chunk received");
                    firstChunk = false;
                }

                totalBytes += read;

                var decoded = decoder.GetChars(buffer, 0, read, chars, 0, flush: false);
                leftover.Append(chars, 0, decoded);
                usage = DrainSseLines(leftover, usage, ref sawDone);

                await response.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                await response.FlushAsync(cancellationToken);
            }

            if (leftover.Length > 0)
            {
                var last = _usageExtractor.TryParseChunk(leftover.ToString());
                if (last is not null)
                    usage = last;
            }

            if (leftover.ToString().Trim() == "data: [DONE]") sawDone = true;
            if (!sawDone) throw new EndOfStreamException("Upstream SSE ended without DONE.");
            if (_httpContextAccessor.HttpContext?.Items[GatewayStreamForwardState.ItemKey] is GatewayStreamForwardState state)
                state.OnCompleted?.Invoke();
            completed = true;
            TryEnqueueStreamUsage(usage);

            _logger.LogInformation("SSE stream completed. Bytes={Bytes}", totalBytes);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("SSE stream cancelled by client.");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SSE stream processing failed.");
            throw;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
            _metrics.Finished(completed);
        }
    }

    private UsageTokenInfo? DrainSseLines(StringBuilder leftover, UsageTokenInfo? current, ref bool sawDone)
    {
        var text = leftover.ToString();
        var lastNewline = text.LastIndexOf('\n');
        if (lastNewline < 0)
            return current;

        var complete = text[..(lastNewline + 1)];
        leftover.Clear();
        leftover.Append(text[(lastNewline + 1)..]);

        foreach (var line in complete.Split('\n'))
        {
            if (line.Trim() == "data: [DONE]") sawDone = true;
            var parsed = _usageExtractor.TryParseChunk(line);
            if (parsed is not null)
                current = parsed;
        }

        return current;
    }

    private void TryEnqueueStreamUsage(UsageTokenInfo? usage)
    {
        var http = _httpContextAccessor.HttpContext;
        if (http?.Items[GatewayStreamForwardState.ItemKey] is not GatewayStreamForwardState state)
            return;

        try
        {
            _usageQueue.Enqueue(new UsageRecord
            {
                Model = state.Model,
                Endpoint = state.Endpoint,
                PromptTokens = usage?.PromptTokens ?? 0,
                CompletionTokens = usage?.CompletionTokens ?? 0,
                TotalTokens = usage?.TotalTokens
                    ?? (usage?.PromptTokens ?? 0) + (usage?.CompletionTokens ?? 0),
                LatencyMs = state.Stopwatch.Elapsed.TotalMilliseconds,
                StatusCode = state.StatusCode,
                Node = state.Node,
                ClientName = state.ClientName,
                IsStreaming = true,
                RequestId = state.RequestId
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Usage enqueue failed after SSE copy");
        }
    }
}
