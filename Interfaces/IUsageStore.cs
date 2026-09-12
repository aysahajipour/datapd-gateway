using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface IUsageStore
{
    Task AddAsync(
        UsageRecord record,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UsageRecord>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UsageRecord>> GetByApiKeyAsync(
        string apiKey,
        CancellationToken cancellationToken = default);

    Task ClearAsync(
        CancellationToken cancellationToken = default);
}
