namespace DataPdAI.Gateway.Contracts.Admin;

public sealed class CreateApiKeyRequest
{
    public Guid UserId { get; set; }

    public string Name { get; set; } = string.Empty;
}