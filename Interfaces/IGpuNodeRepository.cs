using DataPdAI.Gateway.Persistence.Entities;

namespace DataPdAI.Gateway.Interfaces;

public interface IGpuNodeRepository
{
    Task<List<GpuNodeEntity>> GetAllAsync();

    Task<GpuNodeEntity?> GetByNameAsync(
        string name);

    Task AddAsync(
        GpuNodeEntity node);

    Task UpdateAsync(
        GpuNodeEntity node);

    Task DeleteAsync(
        Guid id);
}
