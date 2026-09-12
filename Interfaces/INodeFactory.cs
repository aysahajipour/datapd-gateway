using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface INodeFactory
{
    GpuNode Create(GpuNodeOptions options);
}
