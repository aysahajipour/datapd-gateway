namespace DataPdAI.Gateway.Configuration;

public class CircuitBreakerOptions
{
    public const string SectionName = "CircuitBreaker";


    /// <summary>
    /// Number of consecutive failures before opening circuit.
    /// </summary>
    public int FailureThreshold { get; set; } = 5;



    /// <summary>
    /// How long circuit remains open before trying again.
    /// </summary>
    public int OpenDurationSeconds { get; set; } = 30;



    /// <summary>
    /// Number of successful requests required
    /// in HalfOpen state to close circuit again.
    /// </summary>
    public int HalfOpenSuccessThreshold { get; set; } = 3;
}
