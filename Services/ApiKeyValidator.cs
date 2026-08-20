using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence.Entities;

namespace DataPdAI.Gateway.Services;

public sealed class ApiKeyValidator : IApiKeyValidator
{
    private readonly IApiKeyService _apiKeys;

    public ApiKeyValidator(IApiKeyService apiKeys)
    {
        _apiKeys = apiKeys;
    }

    public Task<ApiKeyEntity?> ValidateAsync(
        string apiKey,
        CancellationToken cancellationToken = default) =>
        _apiKeys.ValidateAsync(apiKey, cancellationToken);
}
