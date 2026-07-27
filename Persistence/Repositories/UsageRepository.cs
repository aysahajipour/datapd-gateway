using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Persistence.Repositories;

public sealed class UsageRepository : IUsageStore
{
    private readonly GatewayDbContext _context;


    public UsageRepository(
        GatewayDbContext context)
    {
        _context = context;
    }



    public async Task AddAsync(
        UsageRecord record,
        CancellationToken cancellationToken = default)
    {

        var apiKey =
            await _context.ApiKeys
                .FirstOrDefaultAsync(
                    x => x.KeyHash == record.ApiKey,
                    cancellationToken);



        if (apiKey is null)
        {
            throw new InvalidOperationException(
                "API Key not found");
        }



        var entity = new UsageRecordEntity
        {
            Id = Guid.NewGuid(),

            Timestamp = record.Timestamp,


            ApiKeyId = apiKey.Id,


            Model = record.Model,

            Endpoint = record.Endpoint,

            PromptTokens = record.PromptTokens,

            CompletionTokens = record.CompletionTokens,

            TotalTokens = record.TotalTokens,

            LatencyMs = record.LatencyMs,

            StatusCode = record.StatusCode,

            Node = record.Node
        };



        await _context
            .UsageRecords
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

            .Include(x => x.ApiKey)

            .OrderByDescending(
                x => x.Timestamp)

            .Select(
                x => Map(x))

            .ToListAsync(
                cancellationToken);
    }







    public async Task<IReadOnlyList<UsageRecord>> GetByApiKeyAsync(
        string apiKey,
        CancellationToken cancellationToken = default)
    {
        return await _context
            .UsageRecords

            .Include(x => x.ApiKey)

            .Where(
                x => x.ApiKey.KeyHash == apiKey)

            .OrderByDescending(
                x => x.Timestamp)

            .Select(
                x => Map(x))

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








    private static UsageRecord Map(
        UsageRecordEntity entity)
    {
        return new UsageRecord
        {
            Timestamp = entity.Timestamp,


            ApiKey = entity.ApiKey.KeyHash,


            Model = entity.Model,


            Endpoint = entity.Endpoint,


            PromptTokens = entity.PromptTokens,


            CompletionTokens = entity.CompletionTokens,


            TotalTokens = entity.TotalTokens,


            LatencyMs = entity.LatencyMs,


            StatusCode = entity.StatusCode,


            Node = entity.Node
        };
    }
}