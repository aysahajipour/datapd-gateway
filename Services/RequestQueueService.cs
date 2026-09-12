using System.Threading;
using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;

public sealed class RequestQueueService : IRequestQueue
{
    private readonly ILogger<RequestQueueService> _logger;

    private readonly int _maxQueueLength;

    private int _currentQueue;

    public RequestQueueService(
        IOptions<GatewayOptions> options,
        ILogger<RequestQueueService> logger)
    {
        _logger = logger;

        _maxQueueLength =
            options.Value.MaxQueueLength;
    }

    public int Count =>
        Volatile.Read(ref _currentQueue);

    public bool TryEnter()
    {
        while (true)
        {
            var current =
                Volatile.Read(ref _currentQueue);

            if (current >= _maxQueueLength)
            {
                _logger.LogWarning(
                    "Gateway queue full ({Current}/{Max})",
                    current,
                    _maxQueueLength);

                return false;
            }

            if (Interlocked.CompareExchange(
                    ref _currentQueue,
                    current + 1,
                    current) == current)
            {
                return true;
            }
        }
    }

    public void Exit()
    {
        while (true)
        {
            var current =
                Volatile.Read(ref _currentQueue);

            if (current <= 0)
            {
                return;
            }

            if (Interlocked.CompareExchange(
                    ref _currentQueue,
                    current - 1,
                    current) == current)
            {
                return;
            }
        }
    }
}
