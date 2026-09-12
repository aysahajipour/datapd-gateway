namespace DataPdAI.Gateway.Streaming;


public class StreamMetrics
{


    private long _activeStreams;


    private long _completedStreams;


    public long ActiveStreams =>
        _activeStreams;


    public long CompletedStreams =>
        _completedStreams;



    public void Started()
    {
        Interlocked.Increment(
            ref _activeStreams);
    }



    public void Finished()
    {
        Interlocked.Decrement(
            ref _activeStreams);

        Interlocked.Increment(
            ref _completedStreams);
    }

}
