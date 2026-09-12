namespace DataPdAI.Gateway.Exceptions;


public sealed class ModelNotFoundException
    : GatewayException
{
    public ModelNotFoundException(string model)
        : base(
            $"Model '{model}' was not found.",
            404,
            "model_not_found",
            "model_not_found")
    {
    }
}
