namespace DataPdAI.Gateway.Interfaces;

public interface ISmsService
{
    Task SendOtpAsync(
        string phoneNumber,
        string code,
        CancellationToken cancellationToken = default);
}
