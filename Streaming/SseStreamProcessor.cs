using System.Buffers;
using DataPdAI.Gateway.Interfaces;


namespace DataPdAI.Gateway.Streaming;


public sealed class SseStreamProcessor : IStreamProcessor
{

    private readonly ILogger<SseStreamProcessor> _logger;

    private readonly StreamMetrics _metrics;



    public SseStreamProcessor(
        ILogger<SseStreamProcessor> logger,
        StreamMetrics metrics)
    {
        _logger = logger;
        _metrics = metrics;
    }





    public async Task ProcessAsync(
        Stream upstream,
        Stream response,
        CancellationToken cancellationToken)
    {

        _metrics.Started();


        var buffer =
            ArrayPool<byte>.Shared.Rent(16 * 1024);



        long totalBytes = 0;

        bool firstChunk = true;



        try
        {

            while (true)
            {

                var read =
                    await upstream.ReadAsync(
                        buffer,
                        cancellationToken);



                if (read == 0)
                    break;



                if (firstChunk)
                {

                    _logger.LogInformation(
                        "First SSE chunk received");


                    firstChunk = false;

                }



                totalBytes += read;



                await response.WriteAsync(
                    buffer.AsMemory(0, read),
                    cancellationToken);



                await response.FlushAsync(
                    cancellationToken);

            }



            _logger.LogInformation(
                "SSE stream completed. Bytes={Bytes}",
                totalBytes);

        }



        catch (OperationCanceledException)
        {

            _logger.LogInformation(
                "SSE stream cancelled by client.");

            throw;

        }



        catch (Exception ex)
        {

            _logger.LogError(
                ex,
                "SSE stream processing failed.");

            throw;

        }



        finally
        {

            ArrayPool<byte>.Shared.Return(
                buffer);



            _metrics.Finished();

        }

    }

}