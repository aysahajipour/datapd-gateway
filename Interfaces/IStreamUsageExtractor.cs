using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface IStreamUsageExtractor
{
    UsageTokenInfo? TryParseChunk(
        string chunk);
}
