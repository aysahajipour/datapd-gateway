namespace DataPdAI.Gateway.Interfaces;

public interface IModelParser
{
    Task<string?> GetModelAsync(HttpContext context);
}
