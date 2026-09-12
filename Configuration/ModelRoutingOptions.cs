namespace DataPdAI.Gateway.Configuration;

public class ModelRoutingOptions
{
    public const string SectionName = "ModelRouting";

    public Dictionary<string, string> Aliases { get; set; } = new();
}
