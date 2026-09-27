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
            .AsNoTracking()
            .OrderByDescending(x => x.Timestamp)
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
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UsageRecord>> GetByApiKeyAsync(
        string apiKey,
        CancellationToken cancellationToken = default)
    {
        return await _context
            .UsageRecords
            .AsNoTracking()
            .Where(
                x =>
                    x.ApiKey != null &&
                    x.ApiKey.KeyHash == apiKey)
            .OrderByDescending(x => x.Timestamp)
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
            .ToListAsync(cancellationToken);
    }

    public async Task ClearAsync(
        CancellationToken cancellationToken = default)
    {
        await _context
            .UsageRecords
            .ExecuteDeleteAsync(cancellationToken);
    }

    public Task<int> CountAsync(
        CancellationToken cancellationToken = default)
    {
        return _context.UsageRecords
            .AsNoTracking()
            .CountAsync(cancellationToken);
    }

    public async Task<long> SumTotalTokensAsync(
        CancellationToken cancellationToken = default)
    {
        if (!await _context.UsageRecords.AnyAsync(cancellationToken))
        {
            return 0;
        }

        return await _context.UsageRecords
            .AsNoTracking()
            .SumAsync(x => (long)x.TotalTokens, cancellationToken);
    }

    public async Task<double> AverageLatencyMsAsync(
        CancellationToken cancellationToken = default)
    {
        if (!await _context.UsageRecords.AnyAsync(cancellationToken))
        {
            return 0;
        }

        return await _context.UsageRecords
            .AsNoTracking()
            .AverageAsync(x => x.LatencyMs, cancellationToken);
    }

    public Task<int> CountByStatusAsync(
        bool successful,
        CancellationToken cancellationToken = default)
    {
        return successful
            ? _context.UsageRecords
                .AsNoTracking()
                .CountAsync(x => x.StatusCode == 200, cancellationToken)
            : _context.UsageRecords
                .AsNoTracking()
                .CountAsync(x => x.StatusCode != 200, cancellationToken);
    }

    public async Task<IReadOnlyList<UsageRecord>> GetRecentAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        if (limit <= 0)
        {
            return Array.Empty<UsageRecord>();
        }

        return await _context
            .UsageRecords
            .AsNoTracking()
            .OrderByDescending(x => x.Timestamp)
            .Take(limit)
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
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UsageAggregateByModel>> GetAggregatesByModelAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.UsageRecords
            .AsNoTracking()
            .GroupBy(x => x.Model)
            .Select(g => new UsageAggregateByModel
            {
                Model = g.Key,
                Requests = g.Count(),
                TotalTokens = g.Sum(x => (long)x.TotalTokens),
                AverageLatencyMs = g.Average(x => x.LatencyMs)
            })
            .OrderByDescending(x => x.Requests)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UsageAggregateByNode>> GetAggregatesByNodeAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.UsageRecords
            .AsNoTracking()
            .GroupBy(x => x.Node)
            .Select(g => new UsageAggregateByNode
            {
                Node = g.Key,
                Requests = g.Count(),
                Successful = g.Count(x => x.StatusCode == 200),
                Failed = g.Count(x => x.StatusCode != 200),
                AverageLatencyMs = g.Average(x => x.LatencyMs)
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UsageAggregateByDay>> GetDailyAggregatesAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.UsageRecords
            .AsNoTracking()
            .GroupBy(x => x.Timestamp.Date)
            .Select(g => new UsageAggregateByDay
            {
                Date = g.Key,
                Requests = g.Count(),
                Tokens = g.Sum(x => (long)x.TotalTokens)
            })
            .OrderBy(x => x.Date)
            .ToListAsync(cancellationToken);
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
