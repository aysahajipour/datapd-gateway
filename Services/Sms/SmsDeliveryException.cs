namespace DataPdAI.Gateway.Services.Sms;

public sealed class SmsDeliveryException : Exception
{
    public int StatusCode { get; }

    public SmsDeliveryException(
        string message,
        int statusCode = StatusCodes.Status503ServiceUnavailable)
        : base(message)
    {
        StatusCode = statusCode;
    }

    public SmsDeliveryException(
        string message,
        int statusCode,
        Exception inner)
        : base(message, inner)
    {
        StatusCode = statusCode;
    }
}
