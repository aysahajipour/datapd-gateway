namespace DataPdAI.Gateway.Interfaces;


public interface IStreamProcessor
{

    Task ProcessAsync(
        Stream upstream,
        Stream response,
        CancellationToken cancellationToken);

}
