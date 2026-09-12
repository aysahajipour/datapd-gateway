namespace DataPdAI.Gateway.Configuration;

public class ClusterOptions
{
    public const string SectionName = "Cluster";

    public List<GpuNodeOptions> Nodes { get; set; } = new();
}
