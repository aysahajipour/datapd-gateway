using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Persistence.Repositories;

public sealed class ApiKeyRepository : IApiKeyRepository
{
    private readonly GatewayDbContext _dbContext;

    public ApiKeyRepository(
        GatewayDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ApiKeyEntity?> GetByHashAsync(
        string hash,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ApiKeys
            .Include(x => x.User)
            .FirstOrDefaultAsync(
                x => x.KeyHash == hash,
                cancellationToken);
    }

    public async Task<ApiKeyEntity?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ApiKeys
            .Include(x => x.User)
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);
    }

    public async Task<List<ApiKeyEntity>> GetUserKeysAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ApiKeys
            .Include(x => x.User)
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(
        ApiKeyEntity entity,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.ApiKeys.AddAsync(
            entity,
            cancellationToken);

        await _dbContext.SaveChangesAsync(
            cancellationToken);
    }

    public async Task UpdateAsync(
        ApiKeyEntity entity,
        CancellationToken cancellationToken = default)
    {
        _dbContext.ApiKeys.Update(entity);

        await _dbContext.SaveChangesAsync(
            cancellationToken);
    }

    public async Task DeleteAsync(
        ApiKeyEntity entity,
        CancellationToken cancellationToken = default)
    {
        _dbContext.ApiKeys.Remove(entity);

        await _dbContext.SaveChangesAsync(
            cancellationToken);
    }
}
