namespace DataPdAI.Gateway.Interfaces;


public interface IModelRegistry
{

    Task<IReadOnlyList<object>> GetModelsAsync(
        CancellationToken cancellationToken = default);

}
