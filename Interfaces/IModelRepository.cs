using DataPdAI.Gateway.Persistence.Entities;

namespace DataPdAI.Gateway.Interfaces;

public interface IModelRepository
{
    Task<List<ModelEntity>> GetAllAsync();

    Task<ModelEntity?> GetByNameAsync(string name);

    Task AddAsync(ModelEntity model);

    Task UpdateAsync(ModelEntity model);

    Task DeleteAsync(Guid id);
}
