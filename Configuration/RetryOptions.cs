namespace DataPdAI.Gateway.Configuration;

public class RetryOptions
{
    public const string SectionName = "Retry";


    public int MaxRetries { get; set; } = 3;


    public int InitialDelayMilliseconds { get; set; } = 200;


    public double BackoffMultiplier { get; set; } = 2;
}
