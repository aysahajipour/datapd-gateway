using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

public sealed class DatabaseApiKeyStore : IApiKeyStore
{
    private readonly IApiKeyService _apiKeys;

    public DatabaseApiKeyStore(IApiKeyService apiKeys)
    {
        _apiKeys = apiKeys;
    }

    public async Task<ApiKey?> GetAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        var entity = await _apiKeys.ValidateAsync(key, cancellationToken);
        if (entity is null)
            return null;

        return new ApiKey
        {
            Id = entity.Id,
            Name = entity.Name,
            // Never keep plaintext secret on the runtime client object.
            Key = string.Empty,
            Owner = entity.User?.Email ?? string.Empty,
            Enabled = entity.IsActive,
            CreatedAt = entity.CreatedAt,
            ExpiresAt = entity.ExpiresAt,
            AllowedModels = ApiKeyService.ParseModels(entity.AllowedModelsJson).ToList(),
            RequestsPerMinute = 60,
            TokensPerMinute = 60000,
            Role = "Standard"
        };
    }

    public Task<IReadOnlyList<ApiKey>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ApiKey> result = Array.Empty<ApiKey>();
        return Task.FromResult(result);
    }

    public Task AddAsync(
        ApiKey apiKey,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException(
            "Use IApiKeyService.CreateAsync for API key creation.");

    public Task UpdateAsync(
        ApiKey apiKey,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException(
            "Use IApiKeyService.UpdateAsync for API key updates.");

    public Task DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException(
            "Use IApiKeyService.RevokeAsync for API key revocation.");
}
