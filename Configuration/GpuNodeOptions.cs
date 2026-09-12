namespace DataPdAI.Gateway.Configuration;

public class GpuNodeOptions
{
    public string Name { get; set; } = string.Empty;


    public string BaseUrl { get; set; } = string.Empty;


    public int Priority { get; set; }


    public int Weight { get; set; }


    public string Model { get; set; } = string.Empty;


    public int MaxConcurrentRequests { get; set; } = 10;
}
