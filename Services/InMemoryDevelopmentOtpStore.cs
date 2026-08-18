using System.Collections.Concurrent;
using DataPdAI.Gateway.Interfaces;

namespace DataPdAI.Gateway.Services;

public sealed class InMemoryDevelopmentOtpStore : IDevelopmentOtpStore
{
    private readonly ConcurrentDictionary<string, DevelopmentOtpEntry> _items = new(StringComparer.Ordinal);

    public void Put(string phoneNumber, string code, DateTime expiresAt)
    {
        _items[phoneNumber] = new DevelopmentOtpEntry
        {
            PhoneNumber = phoneNumber,
            Code = code,
            ExpiresAt = expiresAt
        };
    }

    public bool TryGet(string phoneNumber, out DevelopmentOtpEntry? entry)
    {
        if (_items.TryGetValue(phoneNumber, out entry) && entry.ExpiresAt > DateTime.UtcNow)
            return true;

        entry = null;
        return false;
    }

    public void Remove(string phoneNumber)
    {
        _items.TryRemove(phoneNumber, out _);
    }
}
