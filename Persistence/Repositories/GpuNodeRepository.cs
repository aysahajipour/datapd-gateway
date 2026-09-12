using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Persistence.Repositories;

public sealed class GpuNodeRepository : IGpuNodeRepository
{
    private readonly GatewayDbContext _context;

    public GpuNodeRepository(
        GatewayDbContext context)
    {
        _context = context;
    }

    public async Task<List<GpuNodeEntity>> GetAllAsync()
    {
        return await _context.GpuNodes
            .Include(x => x.Models)
            .OrderBy(x => x.Priority)
            .ToListAsync();
    }

    public async Task<GpuNodeEntity?> GetByNameAsync(
        string name)
    {
        return await _context.GpuNodes
            .FirstOrDefaultAsync(x => x.Name == name);
    }

    public async Task AddAsync(
        GpuNodeEntity node)
    {
        _context.GpuNodes.Add(node);

        await _context.SaveChangesAsync();
    }

    public async Task UpdateAsync(
        GpuNodeEntity node)
    {
        _context.GpuNodes.Update(node);

        await _context.SaveChangesAsync();
    }

    public async Task DeleteAsync(
        Guid id)
    {
        var node =
            await _context.GpuNodes.FindAsync(id);

        if (node == null)
            return;

        _context.GpuNodes.Remove(node);

        await _context.SaveChangesAsync();
    }
}
