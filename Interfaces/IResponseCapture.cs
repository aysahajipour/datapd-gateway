namespace DataPdAI.Gateway.Interfaces;

public interface IResponseCapture
{
    Task<(HttpResponseMessage Response, string Body)> CaptureAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken = default);
}
