using DataPdAI.Gateway.Interfaces;

namespace DataPdAI.Gateway.Services;

public sealed class SmsIrOtpDeliveryService : IOtpDeliveryService
{
    private readonly ISmsService _sms;

    public SmsIrOtpDeliveryService(ISmsService sms)
    {
        _sms = sms;
    }

    public Task SendAsync(
        string phoneNumber,
        string code,
        CancellationToken cancellationToken = default)
    {
        return _sms.SendOtpAsync(phoneNumber, code, cancellationToken);
    }
}
