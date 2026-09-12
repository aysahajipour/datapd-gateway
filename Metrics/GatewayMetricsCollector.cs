using Prometheus;

namespace DataPdAI.Gateway.Metrics;


public sealed class GatewayMetricsCollector
{

    private readonly Counter _requestsTotal;

    private readonly Counter _successTotal;

    private readonly Counter _failureTotal;


    private readonly Histogram _requestDuration;


    private readonly Gauge _activeRequests;



    // ================================
    // Token Metrics
    // ================================

    private readonly Counter _promptTokens;

    private readonly Counter _completionTokens;

    private readonly Counter _totalTokens;



    // ================================
    // Model / Node Metrics
    // ================================

    private readonly Counter _modelRequests;

    private readonly Counter _nodeRequests;


    private readonly Counter _retryTotal;



    public GatewayMetricsCollector()
    {

        _requestsTotal =
            Prometheus.Metrics.CreateCounter(
                "datapdai_gateway_requests_total",
                "Total number of requests received by gateway");



        _successTotal =
            Prometheus.Metrics.CreateCounter(
                "datapdai_gateway_success_total",
                "Total successful inference requests");



        _failureTotal =
            Prometheus.Metrics.CreateCounter(
                "datapdai_gateway_failures_total",
                "Total failed inference requests");




        _requestDuration =
            Prometheus.Metrics.CreateHistogram(
                "datapdai_gateway_request_duration_seconds",
                "Gateway inference latency",
                new HistogramConfiguration
                {
                    Buckets =
                    new[]
                    {
                        0.05,
                        0.1,
                        0.25,
                        0.5,
                        1,
                        2,
                        5,
                        10,
                        30,
                        60
                    }
                });




        _activeRequests =
            Prometheus.Metrics.CreateGauge(
                "datapdai_gateway_active_requests",
                "Currently running inference requests");





        // =============================
        // Tokens
        // =============================


        _promptTokens =
            Prometheus.Metrics.CreateCounter(
                "datapdai_gateway_prompt_tokens_total",
                "Total prompt tokens consumed");



        _completionTokens =
            Prometheus.Metrics.CreateCounter(
                "datapdai_gateway_completion_tokens_total",
                "Total completion tokens generated");



        _totalTokens =
            Prometheus.Metrics.CreateCounter(
                "datapdai_gateway_tokens_total",
                "Total tokens processed");






        // =============================
        // Model Metrics
        // =============================


        _modelRequests =
            Prometheus.Metrics.CreateCounter(
                "datapdai_gateway_model_requests_total",
                "Requests grouped by model",
                new CounterConfiguration
                {
                    LabelNames =
                    new[]
                    {
                        "model"
                    }
                });







        // =============================
        // Node Metrics
        // =============================


        _nodeRequests =
            Prometheus.Metrics.CreateCounter(
                "datapdai_gateway_node_requests_total",
                "Requests grouped by inference node",
                new CounterConfiguration
                {
                    LabelNames =
                    new[]
                    {
                        "node"
                    }
                });








        // =============================
        // Retry Metrics
        // =============================


        _retryTotal =
            Prometheus.Metrics.CreateCounter(
                "datapdai_gateway_retry_total",
                "Total retry attempts");

    }








    public void RequestStarted()
    {

        _requestsTotal.Inc();

        _activeRequests.Inc();

    }









    public void RequestSucceeded(
        double latencySeconds,
        string model,
        string node)
    {

        _successTotal.Inc();


        _requestDuration.Observe(
            latencySeconds);



        _modelRequests
            .WithLabels(model)
            .Inc();



        _nodeRequests
            .WithLabels(node)
            .Inc();

    }









    public void RequestFailed()
    {

        _failureTotal.Inc();

    }









    public void RequestFinished()
    {

        _activeRequests.Dec();

    }









    public void RecordTokens(
        int promptTokens,
        int completionTokens)
    {

        if (promptTokens > 0)
        {
            _promptTokens.Inc(
                promptTokens);
        }



        if (completionTokens > 0)
        {
            _completionTokens.Inc(
                completionTokens);
        }



        _totalTokens.Inc(
            promptTokens +
            completionTokens);

    }









    public void RecordRetry()
    {

        _retryTotal.Inc();

    }

}
