using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface IModelRouter
{
    IReadOnlyList<GpuNode> GetCandidateNodes(string model);
}
