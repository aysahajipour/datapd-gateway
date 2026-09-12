using System.Diagnostics;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;


public sealed class NodeClient : INodeClient
{

    private readonly HttpClient _httpClient;

    private readonly ILogger<NodeClient> _logger;



    public NodeClient(
        HttpClient httpClient,
        ILogger<NodeClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }





    public async Task<NodeHealthResult> CheckHealthAsync(
        GpuNode node,
        CancellationToken cancellationToken = default)
    {

        var stopwatch =
            Stopwatch.StartNew();



        var url =
            $"{node.BaseUrl}/v1/models";



        try
        {

            _logger.LogTrace(
                "Checking node health {Node} => {Url}",
                node.Name,
                url);




            using var response =
                await _httpClient.GetAsync(
                    url,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken);




            stopwatch.Stop();



            var latency =
                stopwatch.Elapsed.TotalMilliseconds;




            if (response.IsSuccessStatusCode)
            {

                return new NodeHealthResult
                {
                    IsHealthy = true,

                    Latency = latency,

                    CheckedAt = DateTime.UtcNow
                };

            }





            return new NodeHealthResult
            {

                IsHealthy = false,

                Latency = latency,

                CheckedAt = DateTime.UtcNow,

                Error =
                    $"HTTP {(int)response.StatusCode}"

            };


        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {

            stopwatch.Stop();


            return new NodeHealthResult
            {

                IsHealthy = false,

                Latency =
                    stopwatch.Elapsed.TotalMilliseconds,

                CheckedAt =
                    DateTime.UtcNow,

                Error =
                    "Health check timeout"

            };

        }
        catch (HttpRequestException)
        {

            stopwatch.Stop();



            return new NodeHealthResult
            {

                IsHealthy = false,

                Latency =
                    stopwatch.Elapsed.TotalMilliseconds,

                CheckedAt =
                    DateTime.UtcNow,

                Error =
                    "Connection failed"

            };

        }
        catch (Exception ex)
        {

            stopwatch.Stop();



            _logger.LogError(
                ex,
                "Unexpected health check error for {Node}",
                node.Name);



            return new NodeHealthResult
            {

                IsHealthy = false,

                Latency =
                    stopwatch.Elapsed.TotalMilliseconds,

                CheckedAt =
                    DateTime.UtcNow,

                Error =
                    "Unknown error"

            };

        }

    }
}
