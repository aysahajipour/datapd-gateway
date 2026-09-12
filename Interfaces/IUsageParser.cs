using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface IUsageParser
{
    UsageTokenInfo Parse(
        string responseBody);
}
