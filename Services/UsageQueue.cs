using System.Collections.Concurrent;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;


public sealed class UsageQueue : IUsageQueue
{

    private readonly ConcurrentQueue<UsageRecord> _queue = new();


    private readonly SemaphoreSlim _signal =
        new(0);



    public void Enqueue(
        UsageRecord record)
    {
        _queue.Enqueue(record);

        _signal.Release();
    }





    public async Task<UsageRecord> DequeueAsync(
        CancellationToken cancellationToken)
    {

        await _signal.WaitAsync(
            cancellationToken);


        _queue.TryDequeue(
            out var record);



        return record!;
    }
}
