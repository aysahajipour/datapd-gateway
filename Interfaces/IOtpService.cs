namespace DataPdAI.Gateway.Interfaces;

public interface IOtpService
{
    Task<OtpRequestResult> RequestAsync(
        string phoneNumber,
        CancellationToken cancellationToken = default);

    Task<OtpVerifyResult> VerifyAsync(
        string phoneNumber,
        string code,
        CancellationToken cancellationToken = default);
}

public sealed class OtpRequestResult
{
    public bool Success { get; init; }
    public int StatusCode { get; init; } = 200;
    public string Message { get; init; } = string.Empty;

    public static OtpRequestResult Ok(string message) =>
        new() { Success = true, StatusCode = 200, Message = message };

    public static OtpRequestResult Fail(string message, int statusCode) =>
        new() { Success = false, StatusCode = statusCode, Message = message };
}

public sealed class OtpVerifyResult
{
    public bool Success { get; init; }
    public int StatusCode { get; init; } = 200;
    public string? Token { get; init; }
    public string? Error { get; init; }

    public static OtpVerifyResult Ok(string token) =>
        new() { Success = true, StatusCode = 200, Token = token };

    public static OtpVerifyResult Fail(string error, int statusCode) =>
        new() { Success = false, StatusCode = statusCode, Error = error };
}
