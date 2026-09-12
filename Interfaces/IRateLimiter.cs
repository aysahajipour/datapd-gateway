using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface IRateLimiter
{
    RateLimitResult CheckRequest(string apiKey);

    void ReleaseRequest(string apiKey);
}
