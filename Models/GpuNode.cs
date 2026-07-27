namespace DataPdAI.Gateway.Models;

public class GpuNode
{
    //----------------------------------------------------
    // Static Configuration
    //----------------------------------------------------

    public string Name { get; set; } = string.Empty;


    public string Url { get; set; } = string.Empty;


    public int Weight { get; set; } = 1;


    /// <summary>
    /// Model loaded on this GPU node.
    /// Example:
    /// Qwen/Qwen2.5-3B-Instruct
    /// </summary>
    public string CurrentModel { get; set; } = string.Empty;



    //----------------------------------------------------
    // Runtime Health
    //----------------------------------------------------

    public bool IsHealthy { get; set; }


    public DateTime LastHealthCheck { get; set; } =
        DateTime.UtcNow;



    //----------------------------------------------------
    // Runtime Metrics
    //----------------------------------------------------

    private int _activeRequests;


    public int ActiveRequests =>
        _activeRequests;


    public void IncrementActiveRequests()
    {
        Interlocked.Increment(
            ref _activeRequests);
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

    /// <summary>
    /// Current circuit state.
    /// </summary>
    public CircuitState CircuitState { get; set; }
        = CircuitState.Closed;



    /// <summary>
    /// Number of consecutive failures.
    /// </summary>
    public int ConsecutiveFailures { get; set; }



    /// <summary>
    /// Number of consecutive successful requests.
    /// </summary>
    public int ConsecutiveSuccesses { get; set; }



    /// <summary>
    /// Time when circuit entered Open state.
    /// </summary>
    public DateTime? CircuitOpenedAt { get; set; }
}