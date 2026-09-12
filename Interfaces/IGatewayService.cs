namespace DataPdAI.Gateway.Interfaces;

public interface IGatewayService
{
    Task<HttpResponseMessage> ForwardAsync(
        HttpContext context,
        CancellationToken cancellationToken = default);
}
