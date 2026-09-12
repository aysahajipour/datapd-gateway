namespace DataPdAI.Gateway.Interfaces;

public interface IRequestQueue
{
    bool TryEnter();

    void Exit();

    int Count { get; }
}
