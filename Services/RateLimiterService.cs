using System.Collections.Concurrent;

using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;

using Microsoft.Extensions.Options;


namespace DataPdAI.Gateway.Services;


public sealed class RateLimiterService : IRateLimiter
{

    private readonly RateLimitOptions _options;



    private readonly ConcurrentDictionary<string, Queue<DateTime>>
        _requests = new();



    private readonly ConcurrentDictionary<string, int>
        _activeRequests = new();



    public RateLimiterService(
        IOptions<RateLimitOptions> options)
    {
        _options = options.Value;
    }







    public bool AllowRequest(
        string apiKey)
    {

        if (!_options.Enabled)
            return true;



        apiKey ??= "anonymous";



        var now =
            DateTime.UtcNow;



        var queue =
            _requests.GetOrAdd(
                apiKey,
                _ => new Queue<DateTime>());




        lock (queue)
        {

            var limit =
                now.AddMinutes(-1);



            while (queue.Count > 0 &&
                  queue.Peek() < limit)
            {
                queue.Dequeue();
            }




            if (queue.Count >=
               _options.RequestsPerMinute)
            {
                return false;
            }



            queue.Enqueue(now);

        }







        var active =
            _activeRequests.AddOrUpdate(
                apiKey,
                1,
                (_, current) =>
                    current + 1);



        if (active >
           _options.MaxConcurrentRequests)
        {

            ReleaseRequest(apiKey);


            return false;

        }



        return true;

    }








    public void ReleaseRequest(
        string apiKey)
    {

        if (string.IsNullOrWhiteSpace(apiKey))
            apiKey = "anonymous";



        if (!_activeRequests.TryGetValue(
            apiKey,
            out var current))
        {
            return;
        }



        if (current <= 1)
        {

            _activeRequests.TryRemove(
                apiKey,
                out _);

            return;

        }





        _activeRequests.AddOrUpdate(
            apiKey,
            0,
            (_, value) =>
                Math.Max(
                    0,
                    value - 1));

    }

}