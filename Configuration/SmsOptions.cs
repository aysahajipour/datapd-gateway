namespace DataPdAI.Gateway.Configuration;

/// <summary>
/// SMS provider configuration.
/// Production: Provider=SmsIr, Enabled=true, ApiKey via env Sms__ApiKey.
/// Default: Enabled=false — no real SMS leaves the process.
/// Contract (SmsIr): POST {BaseUrl}/v1/send/verify with header X-API-KEY.
/// </summary>
public sealed class SmsOptions
{
    public const string SectionName = "Sms";

    public const string ProviderMock = "Mock";

    public const string ProviderSmsIr = "SmsIr";

    public const string ProviderLocalFile = "LocalFile";

    public const string DefaultSmsIrBaseUrl = "https://api.sms.ir";

    public const string DefaultSmsIrVerifyPath = "/v1/send/verify";

    /// <summary>Mock (default/local), LocalFile (development inbox), or SmsIr (production).</summary>
    public string Provider { get; set; } = ProviderMock;

    /// <summary>When false, real SMS.ir traffic must never leave the process.</summary>
    public bool Enabled { get; set; }

    /// <summary>SMS.ir API key. Bind via Sms__ApiKey. Never commit production values.</summary>
    public string? ApiKey { get; set; }

    /// <summary>OTP verify template id (DataPdAI OTP = 704589).</summary>
    public int? TemplateId { get; set; } = 704589;

    /// <summary>Template parameter name (without #). Official examples use "Code".</summary>
    public string TemplateParameterName { get; set; } = "Code";

    public string BaseUrl { get; set; } = DefaultSmsIrBaseUrl;

    public int TimeoutSeconds { get; set; } = 15;

    public bool IsMockProvider =>
        string.IsNullOrWhiteSpace(Provider) ||
        string.Equals(Provider, ProviderMock, StringComparison.OrdinalIgnoreCase);

    public bool IsSmsIrProvider =>
        string.Equals(Provider, ProviderSmsIr, StringComparison.OrdinalIgnoreCase);

    public bool IsLocalFileProvider =>
        string.Equals(Provider, ProviderLocalFile, StringComparison.OrdinalIgnoreCase);

    public bool IsProductionReady =>
        Enabled &&
        IsSmsIrProvider &&
        !string.IsNullOrWhiteSpace(ApiKey) &&
        TemplateId is > 0;
}
