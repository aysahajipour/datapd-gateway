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

            if (node.CircuitState ==
                CircuitState.Closed)
            {
                return true;
            }



            if (node.CircuitState ==
                CircuitState.Open)
            {

                if (!node.CircuitOpenedAt.HasValue)
                    return false;



                var elapsed =
                    DateTime.UtcNow -
                    node.CircuitOpenedAt.Value;



                if (elapsed.TotalSeconds >=
                    _options.OpenDurationSeconds)
                {
                    node.CircuitState =
                        CircuitState.HalfOpen;


                    node.ConsecutiveSuccesses = 0;


                    _logger.LogWarning(
                        "Circuit HALF OPEN for node {Node}",
                        node.Name);


                    return true;
                }


                return false;
            }



            // Half-open: allow successive probe requests until enough successes
            // close the circuit (or a failure re-opens it). Using "== 0" would
            // permanently stick after the first successful probe when
            // HalfOpenSuccessThreshold > 1.
            var threshold = Math.Max(1, _options.HalfOpenSuccessThreshold);
            return node.ConsecutiveSuccesses < threshold;
        }
    }



    public void RecordSuccess(
        GpuNode node)
    {
        lock (node)
        {

            node.ConsecutiveFailures = 0;

            node.ConsecutiveSuccesses++;



            if (node.CircuitState ==
               CircuitState.HalfOpen)
            {

                if (node.ConsecutiveSuccesses >=
                   _options.HalfOpenSuccessThreshold)
                {

                    node.CircuitState =
                        CircuitState.Closed;


                    node.CircuitOpenedAt = null;


                    _logger.LogInformation(
                        "Circuit CLOSED for node {Node}",
                        node.Name);
                }
            }
        }
    }




    public void RecordFailure(
        GpuNode node)
    {
        lock (node)
        {

            node.ConsecutiveFailures++;

            node.ConsecutiveSuccesses = 0;



            if (node.ConsecutiveFailures >=
               _options.FailureThreshold)
            {

                node.CircuitState =
                    CircuitState.Open;


                node.CircuitOpenedAt =
                    DateTime.UtcNow;



                _logger.LogError(
                    "Circuit OPENED for node {Node}",
                    node.Name);
            }

        }
    }
}
