using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;

public sealed class DevelopmentOtpDeliveryService : IOtpDeliveryService
{
    public static readonly EventId GeneratedEvent = new(9101, "DevelopmentOtpGenerated");
    public static readonly EventId CodeEvent = new(9102, "DevelopmentOtpCode");

    private readonly IDevelopmentOtpStore _store;
    private readonly OtpOptions _options;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<DevelopmentOtpDeliveryService> _logger;

    public DevelopmentOtpDeliveryService(
        IDevelopmentOtpStore store,
        IOptions<OtpOptions> options,
        IHostEnvironment environment,
        ILogger<DevelopmentOtpDeliveryService> logger)
    {
        _store = store;
        _options = options.Value;
        _environment = environment;
        _logger = logger;
    }

    public Task SendAsync(
        string phoneNumber,
        string code,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expiresAt = DateTime.UtcNow.AddMinutes(Math.Max(1, _options.ExpirationMinutes));
        _store.Put(phoneNumber, code, expiresAt);

        var masked = PhoneNormalizer.Mask(phoneNumber);
        _logger.LogInformation(
            GeneratedEvent,
            "Development OTP generated for phone {MaskedPhone}",
            masked);

        if (_environment.IsDevelopment())
        {
            _logger.LogInformation(
                CodeEvent,
                "Development OTP code={Code}",
                code);
        }

        return Task.CompletedTask;
    }
}
