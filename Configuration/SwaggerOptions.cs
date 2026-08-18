namespace DataPdAI.Gateway.Configuration;

public sealed class SwaggerOptions
{
    public const string SectionName = "Swagger";

    public bool Enabled { get; set; }

    public bool IsEnabledForEnvironment(bool isDevelopment) =>
        isDevelopment && Enabled;
}
