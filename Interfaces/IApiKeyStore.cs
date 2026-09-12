using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface IApiKeyStore
{
    Task<ApiKey?> GetAsync(
        string key,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ApiKey>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task AddAsync(
        ApiKey apiKey,
        CancellationToken cancellationToken = default);

    Task UpdateAsync(
        ApiKey apiKey,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
