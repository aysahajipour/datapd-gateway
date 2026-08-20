using DataPdAI.Gateway.Contracts;
using DataPdAI.Gateway.Contracts.Admin;
using DataPdAI.Gateway.Persistence.Entities;

namespace DataPdAI.Gateway.Interfaces;

public interface IApiKeyService
{
    Task<CreateApiKeyResponse> CreateAsync(
        CreateApiKeyRequest request,
        CancellationToken cancellationToken = default);

    Task<ApiKeyResponse?> UpdateAsync(
        Guid apiKeyId,
        UpdateApiKeyRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> RevokeAsync(
        Guid apiKeyId,
        CancellationToken cancellationToken = default);

    Task<ApiKeyResponse?> GetAsync(
        Guid apiKeyId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ApiKeyResponse>> ListByUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ApiKeyEntity?> ValidateAsync(
        string apiKey,
        CancellationToken cancellationToken = default);
}
