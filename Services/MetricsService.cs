using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

public class MetricsService : IMetricsService
{
    private int _totalRequests;

    private int _successfulRequests;

    private int _failedRequests;

    private int _activeRequests;


    private double _totalLatency;



    private readonly DateTime _startedAt =
        DateTime.UtcNow;



    private readonly Dictionary<string, NodeMetrics> _nodes
        = new();



    private readonly object _lock = new();



    public void RecordRequest()
    {
        Interlocked.Increment(
            ref _totalRequests);
    }




    public void RecordSuccess(
        double latency,
        string nodeName)
    {
        Interlocked.Increment(
            ref _successfulRequests);



        lock (_lock)
        {
            _totalLatency += latency;



            if (!_nodes.ContainsKey(nodeName))
            {
                _nodes[nodeName] =
                    new NodeMetrics
                    {
                        NodeName = nodeName
                    };
            }



            var node =
                _nodes[nodeName];



            node.TotalRequests++;

            node.SuccessfulRequests++;

            node.LastRequestAt =
                DateTime.UtcNow;



            node.AverageLatencyMs =
                CalculateAverageLatency(
                    node,
                    latency);
        }
    }





    public void RecordFailure(
        string nodeName)
    {
        Interlocked.Increment(
            ref _failedRequests);



        lock (_lock)
        {
            if (!_nodes.ContainsKey(nodeName))
            {
                _nodes[nodeName] =
                    new NodeMetrics
                    {
                        NodeName = nodeName
                    };
            }



            var node =
                _nodes[nodeName];


            node.TotalRequests++;

            node.FailedRequests++;

            node.LastRequestAt =
                DateTime.UtcNow;
        }
    }






    public void IncrementActiveRequests()
    {
        Interlocked.Increment(
            ref _activeRequests);
    }





    public void DecrementActiveRequests()
    {
        Interlocked.Decrement(
            ref _activeRequests);
    }






    public GatewayMetrics GetMetrics()
    {
        double averageLatency = 0;



        lock (_lock)
        {
            if (_successfulRequests > 0)
            {
                averageLatency =
                    _totalLatency /
                    _successfulRequests;
            }



            return new GatewayMetrics
            {
                TotalRequests = Interlocked.CompareExchange(ref _totalRequests, 0, 0),
                SuccessfulRequests = Interlocked.CompareExchange(ref _successfulRequests, 0, 0),
                FailedRequests = Interlocked.CompareExchange(ref _failedRequests, 0, 0),
                ActiveRequests = Interlocked.CompareExchange(ref _activeRequests, 0, 0),
                AverageLatencyMs = averageLatency,


                Nodes =
                    _nodes.Values
                        .Select(x => new NodeMetrics
                        {
                            NodeName =
                                x.NodeName,


                            TotalRequests =
                                x.TotalRequests,


                            SuccessfulRequests =
                                x.SuccessfulRequests,


                            FailedRequests =
                                x.FailedRequests,


                            AverageLatencyMs =
                                x.AverageLatencyMs,


                            LastRequestAt =
                                x.LastRequestAt
                        })
                        .ToList(),


                StartedAt =
                    _startedAt
            };
        }
    }






    public void Reset()
    {
        Interlocked.Exchange(ref _totalRequests, 0);
        Interlocked.Exchange(ref _successfulRequests, 0);
        Interlocked.Exchange(ref _failedRequests, 0);
        Interlocked.Exchange(ref _activeRequests, 0);



        lock (_lock)
        {
            _totalLatency = 0;

            _nodes.Clear();
        }
    }





    private static double CalculateAverageLatency(
    NodeMetrics node,
    double latency)
    {
        if (node.SuccessfulRequests <= 1)
        {
            return latency;
        }

        return
            ((node.AverageLatencyMs *
             (node.SuccessfulRequests - 1))
            + latency)
            / node.SuccessfulRequests;
    }
}
