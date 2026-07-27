namespace DataPdAI.Gateway.Interfaces;

public interface IRateLimiter
{
    bool AllowRequest(string apiKey);

    void ReleaseRequest(string apiKey);
}