using System.Collections.Concurrent;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

public sealed class MemoryUsageStore : IUsageStore
{
    private readonly ConcurrentBag<UsageRecord> _records = new();

    public Task AddAsync(
    UsageRecord record,
    CancellationToken cancellationToken = default)
    {
        Console.WriteLine(
            "====== USAGE STORE ADD ======");

        Console.WriteLine(
            $"Model: {record.Model}");

        Console.WriteLine(
            $"Tokens: {record.TotalTokens}");

        _records.Add(record);

        Console.WriteLine(
            $"Count: {_records.Count}");

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<UsageRecord>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<UsageRecord>>(
            _records
                .OrderByDescending(x => x.Timestamp)
                .ToList());
    }

    public Task<IReadOnlyList<UsageRecord>> GetByApiKeyAsync(
        string apiKey,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<UsageRecord>>(
            _records
                .Where(x => x.ApiKey == apiKey)
                .OrderByDescending(x => x.Timestamp)
                .ToList());
    }

    public Task ClearAsync(
        CancellationToken cancellationToken = default)
    {
        while (_records.TryTake(out _))
        {
        }

        return Task.CompletedTask;
    }
}