namespace DataPdAI.Gateway.Exceptions;


public sealed class QueueCapacityExceededException
    : GatewayException
{
    public QueueCapacityExceededException()
        : base(
            "Request queue capacity exceeded.",
            429,
            "rate_limit_error",
            "queue_capacity_exceeded")
    {
    }
}
