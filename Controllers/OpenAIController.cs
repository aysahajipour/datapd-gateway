using DataPdAI.Gateway.Exceptions;
using DataPdAI.Gateway.Interfaces;
using Microsoft.AspNetCore.Mvc;
using System.Text;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Route("v1")]
public class OpenAIController : ControllerBase
{
    private readonly IGatewayService _gatewayService;
    private readonly ILogger<OpenAIController> _logger;
    private readonly IStreamProcessor _streamProcessor;


    public OpenAIController(
        IGatewayService gatewayService,
        ILogger<OpenAIController> logger,
        IStreamProcessor streamProcessor)
    {
        _gatewayService = gatewayService;
        _logger = logger;
        _streamProcessor = streamProcessor;
    }





    [HttpPost("chat/completions")]
    public async Task ChatCompletions(
        CancellationToken cancellationToken)
    {
        HttpResponseMessage? upstream = null;


        try
        {

            // ================================
            // DEBUG RAW REQUEST BODY
            // ================================

            Request.EnableBuffering();

            Request.Body.Position = 0;


            using (var reader = new StreamReader(
                Request.Body,
                Encoding.UTF8,
                leaveOpen: true))
            {
                var rawBody =
                    await reader.ReadToEndAsync(
                        cancellationToken);


                _logger.LogInformation(
                    "CONTROLLER RAW BODY => {Body}",
                    rawBody);
            }


            Request.Body.Position = 0;





            // ================================
            // Forward Request
            // ================================

            upstream =
                await _gatewayService.ForwardAsync(
                    HttpContext,
                    cancellationToken);





            Response.StatusCode =
                (int)upstream.StatusCode;


            CopyHeaders(upstream);





            var contentType =
                upstream.Content.Headers.ContentType?
                .ToString();



            if (!string.IsNullOrWhiteSpace(contentType))
            {
                Response.ContentType = contentType;
            }





            if (contentType != null &&
                contentType.Contains(
                    "text/event-stream",
                    StringComparison.OrdinalIgnoreCase))
            {

                Response.Headers.Append(
                    "Cache-Control",
                    "no-cache");


                Response.Headers.Append(
                    "X-Accel-Buffering",
                    "no");
            }






            await Response.StartAsync(
                cancellationToken);





            await using var upstreamStream =
                await upstream.Content
                .ReadAsStreamAsync(
                    cancellationToken);





            await _streamProcessor.ProcessAsync(
                upstreamStream,
                Response.Body,
                cancellationToken);





            await Response.Body.FlushAsync(
                cancellationToken);

        }



        catch (NoHealthyNodeException ex)
        {

            _logger.LogWarning(
                ex,
                "No healthy inference node available");


            if (!Response.HasStarted)
            {

                Response.StatusCode =
                    StatusCodes.Status503ServiceUnavailable;


                await Response.WriteAsJsonAsync(
                    new
                    {
                        error = new
                        {
                            message =
                                "No healthy inference node available.",

                            type =
                                "server_error",

                            code =
                                "model_unavailable"
                        }
                    },
                    cancellationToken);
            }

        }




        catch (OperationCanceledException)
        {

            _logger.LogInformation(
                "Client disconnected during OpenAI request");

        }




        catch (Exception ex)
        {

            _logger.LogError(
                ex,
                "OpenAI proxy failed");



            if (!Response.HasStarted)
            {

                Response.StatusCode =
                    StatusCodes.Status500InternalServerError;



                await Response.WriteAsJsonAsync(
                    new
                    {
                        error = new
                        {
                            message =
                                "DataPdAI Gateway error",

                            type =
                                "gateway_error"
                        }
                    },
                    cancellationToken);
            }

        }




        finally
        {
            upstream?.Dispose();
        }
    }







    private void CopyHeaders(
        HttpResponseMessage response)
    {

        foreach (var header in response.Headers)
        {

            if (IsHopByHop(header.Key))
                continue;


            Response.Headers.TryAdd(
                header.Key,
                header.Value.ToArray());
        }





        foreach (var header in response.Content.Headers)
        {

            if (IsHopByHop(header.Key))
                continue;


            Response.Headers.TryAdd(
                header.Key,
                header.Value.ToArray());
        }





        Response.Headers.Remove(
            "transfer-encoding");
    }







    private static bool IsHopByHop(
        string header)
    {

        return header.Equals(
                "Connection",
                StringComparison.OrdinalIgnoreCase)

            || header.Equals(
                "Keep-Alive",
                StringComparison.OrdinalIgnoreCase)

            || header.Equals(
                "Proxy-Authenticate",
                StringComparison.OrdinalIgnoreCase)

            || header.Equals(
                "Proxy-Authorization",
                StringComparison.OrdinalIgnoreCase)

            || header.Equals(
                "TE",
                StringComparison.OrdinalIgnoreCase)

            || header.Equals(
                "Trailer",
                StringComparison.OrdinalIgnoreCase)

            || header.Equals(
                "Transfer-Encoding",
                StringComparison.OrdinalIgnoreCase)

            || header.Equals(
                "Upgrade",
                StringComparison.OrdinalIgnoreCase);
    }
}