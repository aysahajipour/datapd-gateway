namespace DataPdAI.Gateway.Configuration;

public class GpuNodeOptions
{
    public string Name { get; set; } = string.Empty;

    public string Url { get; set; } = string.Empty;

    public int Weight { get; set; }

    public string Model { get; set; } = string.Empty;
}