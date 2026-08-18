namespace DataPdAI.Gateway.Contracts.Auth;

public sealed class OtpRequestDto
{
    public string PhoneNumber { get; set; } = string.Empty;
}

public sealed class OtpVerifyDto
{
    public string PhoneNumber { get; set; } = string.Empty;

    public string Code { get; set; } = string.Empty;
}
