using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Security;

public static class RateLimitBucketKey
{
    /// <summary>
    /// Prefer authenticated API client Id; otherwise remote IP; else anonymous.
    /// </summary>
    public static string Resolve(HttpContext context)
    {
        if (context.Items.TryGetValue("ApiClient", out var clientObj) &&
            clientObj is ApiKey client &&
            client.Id != Guid.Empty)
        {
            return "key:" + client.Id.ToString("N");
        }

        var ip = context.Connection.RemoteIpAddress?.ToString();
        if (!string.IsNullOrWhiteSpace(ip))
            return "ip:" + ip;

        return "anonymous";
    }
}
