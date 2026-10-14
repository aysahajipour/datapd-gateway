using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;

public class CircuitBreakerService : ICircuitBreaker
{
    private readonly CircuitBreakerOptions _options;
    private readonly ILogger<CircuitBreakerService> _logger;

    public CircuitBreakerService(
        IOptions<CircuitBreakerOptions> options,
        ILogger<CircuitBreakerService> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public bool CanExecute(GpuNode node)
    {
        lock (node)
        {
            if (node.CircuitState == CircuitState.Closed)
            {
                return true;
            }

            if (node.CircuitState == CircuitState.Open)
            {
                if (!node.CircuitOpenedAt.HasValue)
                {
                    return false;
                }

                var elapsed =
                    DateTime.UtcNow - node.CircuitOpenedAt.Value;

                if (elapsed.TotalSeconds < _options.OpenDurationSeconds)
                {
                    return false;
                }

                node.CircuitState = CircuitState.HalfOpen;
                node.ConsecutiveSuccesses = 0;
                node.HalfOpenProbeInProgress = false;

                _logger.LogWarning(
                    "Circuit HALF OPEN for node {Node}",
                    node.Name);
            }

            // HalfOpen: allow exactly one in-flight probe.
            if (node.HalfOpenProbeInProgress)
            {
                return false;
            }

            node.HalfOpenProbeInProgress = true;
            return true;
        }
    }

    public void RecordSuccess(GpuNode node)
    {
        lock (node)
        {
            node.ConsecutiveFailures = 0;

            if (node.CircuitState == CircuitState.HalfOpen)
            {
                node.HalfOpenProbeInProgress = false;
                node.ConsecutiveSuccesses++;

                if (node.ConsecutiveSuccesses >=
                    _options.HalfOpenSuccessThreshold)
                {
                    node.CircuitState = CircuitState.Closed;
                    node.CircuitOpenedAt = null;
                    node.HalfOpenProbeInProgress = false;

                    _logger.LogInformation(
                        "Circuit CLOSED for node {Node}",
                        node.Name);
                }

                return;
            }

            node.ConsecutiveSuccesses++;
        }
    }

    public void RecordFailure(GpuNode node)
    {
        lock (node)
        {
            node.ConsecutiveSuccesses = 0;
            node.HalfOpenProbeInProgress = false;
            node.ConsecutiveFailures++;

            // A failed HalfOpen probe reopens the circuit immediately.
            if (node.CircuitState == CircuitState.HalfOpen ||
                node.ConsecutiveFailures >= _options.FailureThreshold)
            {
                node.CircuitState = CircuitState.Open;
                node.CircuitOpenedAt = DateTime.UtcNow;

                _logger.LogError(
                    "Circuit OPENED for node {Node}",
                    node.Name);
            }
        }
    }
}
