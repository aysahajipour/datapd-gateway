using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Interfaces;

public interface ICircuitBreaker
{
    bool CanExecute(GpuNode node);

    void RecordSuccess(GpuNode node);

    void RecordFailure(GpuNode node);
}
