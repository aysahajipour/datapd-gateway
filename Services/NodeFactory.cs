using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

public class NodeFactory : INodeFactory
{
    public GpuNode Create(GpuNodeOptions options)
    {
        return new GpuNode
        {
            Name = options.Name,

            Url = options.Url,

            Weight = options.Weight,

            CurrentModel = options.Model,

            IsHealthy = false,

            QueueLength = 0,

            GpuMemoryUsage = 0,

            AverageLatency = 0,

            CircuitState = CircuitState.Closed
        };
    }
}