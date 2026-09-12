using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface IUsageQueue
{
    void Enqueue(
        UsageRecord record);


    Task<UsageRecord> DequeueAsync(
        CancellationToken cancellationToken);
}
