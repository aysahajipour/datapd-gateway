namespace DataPdAI.Gateway.Exceptions;


public sealed class CircuitOpenException
    : GatewayException
{
    public CircuitOpenException(
        string? message = null)
        : base(
            message ?? "Circuit breaker is open.",
            503,
            "circuit_open",
            "circuit_breaker_open")
    {
    }
}
