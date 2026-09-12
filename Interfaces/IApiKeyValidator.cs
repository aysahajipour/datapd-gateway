using DataPdAI.Gateway.Persistence.Entities;

namespace DataPdAI.Gateway.Interfaces;

public interface IApiKeyValidator
{
    Task<ApiKeyEntity?> ValidateAsync(
        string apiKey,
        CancellationToken cancellationToken = default);
}
