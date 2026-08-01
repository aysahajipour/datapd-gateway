using DataPdAI.Gateway.Persistence.Entities;

namespace DataPdAI.Gateway.Interfaces;

public interface IApiKeyService
{
    Task<string> CreateAsync(
        Guid userId,
        string name,
        CancellationToken cancellationToken = default);

    Task<ApiKeyEntity?> ValidateAsync(
        string apiKey,
        CancellationToken cancellationToken = default);

    Task RevokeAsync(
        Guid apiKeyId,
        CancellationToken cancellationToken = default);
}