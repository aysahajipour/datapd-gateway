namespace DataPdAI.Gateway.Streaming;


public static class SseParser
{


    public static bool IsSse(
        string? contentType)
    {
        return contentType != null &&
               contentType.Contains(
                   "text/event-stream",
                   StringComparison.OrdinalIgnoreCase);
    }




    public static string ExtractData(
        string line)
    {

        if (!line.StartsWith("data:"))
            return string.Empty;


        return line.Substring(5).Trim();

    }


}
