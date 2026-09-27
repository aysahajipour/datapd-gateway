using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence.Entities;

namespace DataPdAI.Gateway.Services;

public sealed class ApiKeyService : IApiKeyService
{
    private readonly IApiKeyRepository _repository;

    public ApiKeyService(
        IApiKeyRepository repository)
    {
        _repository = repository;
    }

    public async Task<string> CreateAsync(
        Guid userId,
        string name,
        CancellationToken cancellationToken = default)
    {
        var apiKey =
            $"sk_live_{Guid.NewGuid():N}{Guid.NewGuid():N}";

        var entity = new ApiKeyEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = name,
            KeyHash = ApiKeyHasher.ComputeHash(apiKey),
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };

        await _repository.AddAsync(
            entity,
            cancellationToken);

        return apiKey;
    }

    public async Task<ApiKeyEntity?> ValidateAsync(
        string apiKey,
        CancellationToken cancellationToken = default)
    {
        var hash =
            ApiKeyHasher.ComputeHash(apiKey);

        var entity =
            await _repository.GetByHashAsync(
                hash,
                cancellationToken);

        if (entity == null)
            return null;

        if (!entity.IsActive)
            return null;

        entity.LastUsedAt = DateTime.UtcNow;

        await _repository.UpdateAsync(
            entity,
            cancellationToken);

        return entity;
    }

    public async Task RevokeAsync(
        Guid apiKeyId,
        CancellationToken cancellationToken = default)
    {
        var entity =
            await _repository.GetByIdAsync(
                apiKeyId,
                cancellationToken);

        if (entity == null)
            return;

        entity.IsActive = false;

        await _repository.UpdateAsync(
            entity,
            cancellationToken);
    }

}