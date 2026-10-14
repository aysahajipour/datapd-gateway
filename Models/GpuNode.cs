namespace DataPdAI.Gateway.Models;

public class GpuNode
{
    //----------------------------------------------------
    // Static Configuration
    //----------------------------------------------------

    public string Name { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = string.Empty;

    public int Priority { get; set; }

    public int Weight { get; set; } = 1;

    public string CurrentModel { get; set; } = string.Empty;

    //----------------------------------------------------
    // Runtime State
    //----------------------------------------------------

    public bool IsHealthy { get; set; }

    public DateTime LastHealthCheck { get; set; }
        = DateTime.UtcNow;

    public int CurrentLoad { get; set; }

    public int MaxConcurrentRequests { get; set; } = 10;

    //----------------------------------------------------
    // Runtime Metrics
    //----------------------------------------------------

    private int _activeRequests;

    public int ActiveRequests => _activeRequests;

    public void IncrementActiveRequests()
    {
        Interlocked.Increment(ref _activeRequests);
    }

    public void DecrementActiveRequests()
    {
        while (true)
        {
            var current = _activeRequests;

            if (current == 0)
                return;

            if (Interlocked.CompareExchange(
                ref _activeRequests,
                current - 1,
                current) == current)
            {
                return;
            }
        }
    }

    public int QueueLength { get; set; }

    public double GpuMemoryUsage { get; set; }

    public double AverageLatency { get; set; }

    //----------------------------------------------------
    // Circuit Breaker
    //----------------------------------------------------

    public CircuitState CircuitState { get; set; }
        = CircuitState.Closed;

    public int ConsecutiveFailures { get; set; }

    public int ConsecutiveSuccesses { get; set; }

    public DateTime? CircuitOpenedAt { get; set; }

    // Guards the single probe allowed while the circuit is HalfOpen.
    public bool HalfOpenProbeInProgress { get; set; }
}