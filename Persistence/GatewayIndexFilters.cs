namespace DataPdAI.Gateway.Persistence;

/// <summary>
/// Filtered unique indexes for PostgreSQL use double-quoted identifiers.
/// </summary>
public static class GatewayIndexFilters
{
    public static string NotNull(string column, bool isNpgsql = true) =>
        isNpgsql
            ? $"\"{column}\" IS NOT NULL"
            : $"[{column}] IS NOT NULL";
}
