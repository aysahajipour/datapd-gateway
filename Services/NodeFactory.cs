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

            BaseUrl = options.Url,

            Weight = options.Weight,

            Priority = options.Priority,

            CurrentModel = options.Model,


            IsHealthy = true,


            MaxConcurrentRequests =
                options.MaxConcurrentRequests <= 0
                ? 10
                : options.MaxConcurrentRequests,


            QueueLength = 0,

            GpuMemoryUsage = 0,

            AverageLatency = 0,

            CircuitState = CircuitState.Closed
        };
    }
}