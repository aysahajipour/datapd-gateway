using DataPdAI.Gateway.Interfaces;

namespace DataPdAI.Gateway.Services;


public sealed class ResponseCapture : IResponseCapture
{

    public async Task<(HttpResponseMessage Response, string Body)> CaptureAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken = default)
    {

        var body =
            await response.Content.ReadAsStringAsync(
                cancellationToken);



        var contentType =
            response.Content.Headers.ContentType?.MediaType
            ?? "application/json";



        var newContent =
            new StringContent(
                body,
                System.Text.Encoding.UTF8,
                contentType);



        response.Content = newContent;



        return
        (
            response,
            body
        );

    }

}
