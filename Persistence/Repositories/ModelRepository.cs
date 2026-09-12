using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Persistence.Repositories;

public sealed class ModelRepository : IModelRepository
{
    private readonly GatewayDbContext _context;

    public ModelRepository(
        GatewayDbContext context)
    {
        _context = context;
    }

    public async Task<List<ModelEntity>> GetAllAsync()
    {
        return await _context.Models
            .OrderBy(x => x.Name)
            .ToListAsync();
    }

    public async Task<ModelEntity?> GetByNameAsync(
        string name)
    {
        return await _context.Models
            .FirstOrDefaultAsync(x => x.Name == name);
    }

    public async Task AddAsync(
        ModelEntity model)
    {
        _context.Models.Add(model);

        await _context.SaveChangesAsync();
    }

    public async Task UpdateAsync(
        ModelEntity model)
    {
        _context.Models.Update(model);

        await _context.SaveChangesAsync();
    }

    public async Task DeleteAsync(
        Guid id)
    {
        var model =
            await _context.Models.FindAsync(id);

        if (model == null)
            return;

        _context.Models.Remove(model);

        await _context.SaveChangesAsync();
    }
}
