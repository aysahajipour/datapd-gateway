using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;

public sealed class DatabaseApiKeyStore : IApiKeyStore
{
    private readonly IApiKeyRepository _repository;
    private readonly ApiKeyOptions _options;

    public DatabaseApiKeyStore(
        IApiKeyRepository repository,
        IOptions<ApiKeyOptions> options)
    {
        _repository = repository;
        _options = options.Value;
    }

    public async Task<ApiKey?> GetAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        var hash = ApiKeyHasher.ComputeHash(key);

        var entity =
            await _repository.GetByHashAsync(
                hash,
                cancellationToken);

        if (entity == null)
        {
            return null;
        }

        var allowedModels =
            _options.DefaultAllowedModels?.Count > 0
                ? _options.DefaultAllowedModels.ToList()
                : new List<string>();

        return new ApiKey
        {
            Id = entity.Id,

            Name = entity.Name,

            Key = string.Empty,

            Owner =
                entity.User != null
                    ? entity.User.Name
                    : string.Empty,

            Enabled =
                entity.IsActive,

            CreatedAt =
                entity.CreatedAt,

            AllowedModels = allowedModels,

            RequestsPerMinute = 60,

            TokensPerMinute = 60000,

            Role = "Standard"
        };
    }

    public Task<IReadOnlyList<ApiKey>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ApiKey> result =
            Array.Empty<ApiKey>();

        return Task.FromResult(result);
    }

    public Task AddAsync(
        ApiKey apiKey,
        CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException(
            "API Key creation will be implemented with Admin Panel.");
    }

    public Task UpdateAsync(
        ApiKey apiKey,
        CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException(
            "API Key update will be implemented with Admin Panel.");
    }

    public Task DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException(
            "API Key deletion will be implemented with Admin Panel.");
    }

}
