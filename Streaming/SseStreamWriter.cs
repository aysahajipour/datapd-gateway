namespace DataPdAI.Gateway.Streaming;


public static class SseStreamWriter
{


    public static void Configure(
        HttpResponse response)
    {

        response.ContentType =
            "text/event-stream";


        response.Headers.Append(
            "Cache-Control",
            "no-cache");


        response.Headers.Append(
            "Connection",
            "keep-alive");


        response.Headers.Append(
            "X-Accel-Buffering",
            "no");

    }

}
