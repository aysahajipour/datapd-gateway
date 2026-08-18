namespace DataPdAI.Gateway.Interfaces;

public sealed class DevelopmentOtpEntry
{
    public required string PhoneNumber { get; init; }
    public required string Code { get; init; }
    public required DateTime ExpiresAt { get; init; }
}

public interface IDevelopmentOtpStore
{
    void Put(string phoneNumber, string code, DateTime expiresAt);

    bool TryGet(string phoneNumber, out DevelopmentOtpEntry? entry);

    void Remove(string phoneNumber);
}
