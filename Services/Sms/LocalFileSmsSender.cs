using System.Text.Json;

namespace DataPdAI.Gateway.Services.Sms;

/// <summary>
/// Local development inbox. Never serves codes over HTTP or sends real SMS.
/// </summary>
public sealed class LocalFileSmsSender : ISmsSender
{
    private readonly string _path;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public LocalFileSmsSender(IWebHostEnvironment environment)
    {
        if (!environment.IsDevelopment())
            throw new InvalidOperationException("Local SMS is Development-only.");

        _path = Path.GetFullPath(
            Path.Combine(environment.ContentRootPath, "../../.local/sms-outbox.jsonl"));

        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
    }

    public async Task SendOtpAsync(
        string phoneNumber,
        string otpCode,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var line = JsonSerializer.Serialize(new
            {
                phone = phoneNumber,
                code = otpCode,
                createdAt = DateTime.UtcNow
            });

            await File.AppendAllTextAsync(_path, line + Environment.NewLine, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }
}
