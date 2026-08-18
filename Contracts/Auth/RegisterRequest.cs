namespace DataPdAI.Gateway.Contracts.Auth;

public sealed class RegisterRequest
{
    public string Email { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string? PhoneNumber { get; set; }
}
