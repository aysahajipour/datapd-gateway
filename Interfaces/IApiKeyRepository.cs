using DataPdAI.Gateway.Persistence.Entities;

namespace DataPdAI.Gateway.Interfaces
{
    public interface IApiKeyRepository
    {
        Task<ApiKeyEntity?> GetByHashAsync(
            string hash,
            CancellationToken cancellationToken = default);

        Task<ApiKeyEntity?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken = default);

        Task<List<ApiKeyEntity>> GetUserKeysAsync(
            Guid userId,
            CancellationToken cancellationToken = default);

        Task AddAsync(
            ApiKeyEntity entity,
            CancellationToken cancellationToken = default);

        Task UpdateAsync(
            ApiKeyEntity entity,
            CancellationToken cancellationToken = default);

        Task DeleteAsync(
            ApiKeyEntity entity,
            CancellationToken cancellationToken = default);
    }
}
