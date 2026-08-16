using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence.Entities;

namespace DataPdAI.Gateway.Services;

public sealed class ApiKeyValidator : IApiKeyValidator
{
    private readonly IApiKeyRepository _repository;

    public ApiKeyValidator(
        IApiKeyRepository repository)
    {
        _repository = repository;
    }

    public async Task<ApiKeyEntity?> ValidateAsync(
        string apiKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return null;
        }

        var hash = ApiKeyHasher.ComputeHash(apiKey);

        var entity =
            await _repository.GetByHashAsync(
                hash,
                cancellationToken);

        if (entity == null)
        {
            return null;
        }

        if (!entity.IsActive)
        {
            return null;
        }

        entity.LastUsedAt = DateTime.UtcNow;

        await _repository.UpdateAsync(
            entity,
            cancellationToken);

        return entity;
    }

}
