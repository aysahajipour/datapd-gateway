namespace DataPdAI.Gateway.Exceptions;


public sealed class NoHealthyNodeException
    : GatewayException
{
    public NoHealthyNodeException()
        : base(
            "No healthy inference node available.",
            503,
            "service_unavailable",
            "no_healthy_node")
    {
    }
}
