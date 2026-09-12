using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Persistence.Repositories;

public sealed class UsageRepository : IUsageStore
{
    private readonly GatewayDbContext _context;
    private readonly ILogger<UsageRepository> _logger;


    public UsageRepository(
        GatewayDbContext context,
        ILogger<UsageRepository> logger)
    {
        _context = context;
        _logger = logger;
    }



    public async Task AddAsync(
        UsageRecord record,
        CancellationToken cancellationToken = default)
    {
        ApiKeyEntity? apiKey = null;


        if (!string.IsNullOrWhiteSpace(record.ApiKey))
        {
            apiKey =
                await _context.ApiKeys
                    .FirstOrDefaultAsync(
                        x => x.KeyHash == record.ApiKey,
                        cancellationToken);
        }



        if (apiKey == null)
        {
            _logger.LogWarning(
                "API Key not found. Saving usage without relation. KeyPrefix={Prefix}",
                GetKeyPrefix(record.ApiKey));
        }



        var entity = new UsageRecordEntity
        {
            Id = Guid.NewGuid(),


            Timestamp =
                record.Timestamp == default
                    ? DateTime.UtcNow
                    : record.Timestamp,


            ApiKeyId = apiKey?.Id,


            ClientName = string.Empty,


            Model = record.Model,


            Endpoint = record.Endpoint,


            PromptTokens = record.PromptTokens,


            CompletionTokens = record.CompletionTokens,


            TotalTokens = record.TotalTokens,


            LatencyMs = record.LatencyMs,


            StatusCode = record.StatusCode,


            Node = record.Node
        };



        await _context.UsageRecords
            .AddAsync(
                entity,
                cancellationToken);



        await _context.SaveChangesAsync(
            cancellationToken);
    }







    public async Task<IReadOnlyList<UsageRecord>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context
            .UsageRecords

            .OrderByDescending(
                x => x.Timestamp)

            .Select(x => new UsageRecord
            {
                Timestamp = x.Timestamp,


                ApiKey =
                    x.ApiKey != null
                        ? x.ApiKey.KeyHash
                        : string.Empty,


                Model = x.Model,


                Endpoint = x.Endpoint,


                PromptTokens = x.PromptTokens,


                CompletionTokens = x.CompletionTokens,


                TotalTokens = x.TotalTokens,


                LatencyMs = x.LatencyMs,


                StatusCode = x.StatusCode,


                Node = x.Node

            })

            .ToListAsync(
                cancellationToken);
    }







    public async Task<IReadOnlyList<UsageRecord>> GetByApiKeyAsync(
        string apiKey,
        CancellationToken cancellationToken = default)
    {
        return await _context
            .UsageRecords

            .Where(
                x =>
                    x.ApiKey != null &&
                    x.ApiKey.KeyHash == apiKey)

            .OrderByDescending(
                x => x.Timestamp)

            .Select(x => new UsageRecord
            {
                Timestamp = x.Timestamp,


                ApiKey =
                    x.ApiKey != null
                        ? x.ApiKey.KeyHash
                        : string.Empty,


                Model = x.Model,


                Endpoint = x.Endpoint,


                PromptTokens = x.PromptTokens,


                CompletionTokens = x.CompletionTokens,


                TotalTokens = x.TotalTokens,


                LatencyMs = x.LatencyMs,


                StatusCode = x.StatusCode,


                Node = x.Node

            })

            .ToListAsync(
                cancellationToken);
    }







    public async Task ClearAsync(
        CancellationToken cancellationToken = default)
    {
        await _context
            .UsageRecords

            .ExecuteDeleteAsync(
                cancellationToken);
    }







    private static string GetKeyPrefix(
        string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return "EMPTY";


        if (key.Length <= 8)
            return key;


        return key[..8] + "...";
    }
}
