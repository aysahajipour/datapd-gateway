using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using DataPdAI.Gateway.Persistence.Repositories;

namespace DataPdAI.Gateway.Services;

public sealed class DatabaseApiKeyStore : IApiKeyStore
{
    private readonly IApiKeyRepository _repository;


    public DatabaseApiKeyStore(
        IApiKeyRepository repository)
    {
        _repository = repository;
    }



    public async Task<ApiKey?> GetAsync(
        string key,
        CancellationToken cancellationToken = default)
    {

        var entity =
            await _repository.GetByHashAsync(
                key,
                cancellationToken);



        if (entity == null)
        {
            return null;
        }




        return new ApiKey
        {
            Id = entity.Id,

            Name = entity.Name,

            Key = key,

            Owner =
                entity.User != null
                    ? entity.User.Name
                    : string.Empty,

            Enabled =
                entity.IsActive,

            CreatedAt =
                entity.CreatedAt,


            AllowedModels =
            {
                "Qwen/Qwen2.5-3B-Instruct-AWQ",
                "Qwen/Qwen2.5-1.5B-Instruct"
            },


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