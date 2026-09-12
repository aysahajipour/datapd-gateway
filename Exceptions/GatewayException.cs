namespace DataPdAI.Gateway.Exceptions;


public class GatewayException : Exception
{
    public int StatusCode { get; }

    public string ErrorType { get; }

    public string ErrorCode { get; }


    public GatewayException(
        string message,
        int statusCode,
        string errorType,
        string errorCode)
        : base(message)
    {
        StatusCode = statusCode;
        ErrorType = errorType;
        ErrorCode = errorCode;
    }
}
