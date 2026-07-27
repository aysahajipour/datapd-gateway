using System.Collections.Concurrent;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

public sealed class MemoryApiKeyStore : IApiKeyStore
{
    private readonly ConcurrentDictionary<string, ApiKey> _keys =
        new(StringComparer.Ordinal);

    public MemoryApiKeyStore()
    {
        Seed();
    }

    private void Seed()
    {
        var apiKey = new ApiKey
        {
            Id = Guid.NewGuid(),

            Name = "Development",

            Owner = "Local",

            Key = "test-key",

            Role = "Administrator",

            Enabled = true,

            RequestsPerMinute = 1000,

            TokensPerMinute = 1_000_000
        };

        apiKey.AllowedModels.Add(
            "Qwen/Qwen2.5-3B-Instruct");

        _keys.TryAdd(
            apiKey.Key,
            apiKey);
    }

    public Task<ApiKey?> GetAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        _keys.TryGetValue(
            key,
            out var apiKey);

        return Task.FromResult(apiKey);
    }

    public Task<IReadOnlyList<ApiKey>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ApiKey> result =
            _keys.Values.ToList();

        return Task.FromResult(result);
    }

    public Task AddAsync(
        ApiKey apiKey,
        CancellationToken cancellationToken = default)
    {
        _keys.TryAdd(
            apiKey.Key,
            apiKey);

        return Task.CompletedTask;
    }

    public Task UpdateAsync(
        ApiKey apiKey,
        CancellationToken cancellationToken = default)
    {
        _keys.AddOrUpdate(
            apiKey.Key,
            apiKey,
            (_, _) => apiKey);

        return Task.CompletedTask;
    }

    public Task DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var item =
            _keys.FirstOrDefault(x => x.Value.Id == id);

        if (!string.IsNullOrWhiteSpace(item.Key))
        {
            _keys.TryRemove(
                item.Key,
                out _);
        }

        return Task.CompletedTask;
    }
}