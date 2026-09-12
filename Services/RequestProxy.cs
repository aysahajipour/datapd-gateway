using DataPdAI.Gateway.Interfaces;
using System.Diagnostics;

namespace DataPdAI.Gateway.Services;


public class RequestProxy : IRequestProxy
{

    private readonly HttpClient _httpClient;

    private readonly ILogger<RequestProxy> _logger;



    public RequestProxy(
        HttpClient httpClient,
        ILogger<RequestProxy> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }





    public async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken = default)
    {

        var stopwatch =
            Stopwatch.StartNew();



        try
        {

            _logger.LogInformation(
                "Proxying request {Method} {Uri}",
                request.Method,
                request.RequestUri);



            var response =
                await _httpClient.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken);



            stopwatch.Stop();



            _logger.LogInformation(
                "Upstream response {StatusCode} received in {Elapsed}ms",
                (int)response.StatusCode,
                stopwatch.ElapsedMilliseconds);



            return response;


        }
        catch (OperationCanceledException)
        {

            stopwatch.Stop();



            _logger.LogWarning(
                "Proxy request cancelled after {Elapsed}ms",
                stopwatch.ElapsedMilliseconds);



            throw;

        }
        catch (HttpRequestException ex)
        {

            stopwatch.Stop();



            _logger.LogError(
                ex,
                "Upstream connection failed after {Elapsed}ms",
                stopwatch.ElapsedMilliseconds);



            throw;

        }
        catch (Exception ex)
        {

            stopwatch.Stop();



            _logger.LogError(
                ex,
                "Unexpected proxy error after {Elapsed}ms",
                stopwatch.ElapsedMilliseconds);



            throw;

        }
    }
}
