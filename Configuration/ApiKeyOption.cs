namespace DataPdAI.Gateway.Configuration;


public sealed class ApiKeyOptions
{
    public const string SectionName = "ApiKey";


    public bool Enabled { get; set; } = true;


    public List<ApiClient> Clients { get; set; }
        = new();


    /// <summary>
    /// Models allowed for DB-backed API keys when no per-key allow-list exists.
    /// </summary>
    public List<string> DefaultAllowedModels { get; set; } = new();
}





public sealed class ApiClient
{

    public string Key { get; set; }
        = string.Empty;



    public string ClientName { get; set; }
        = string.Empty;



    public bool Active { get; set; }
        = true;



    public List<string> AllowedModels { get; set; }
        = new();



    public long MonthlyLimit { get; set; }
        = long.MaxValue;



    public int RequestsPerMinute { get; set; }
        = 60;



    public int MaxConcurrentRequests { get; set; }
        = 5;

}