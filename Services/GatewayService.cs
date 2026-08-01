using System.Diagnostics;

using DataPdAI.Gateway.Exceptions;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using DataPdAI.Gateway.Metrics;


namespace DataPdAI.Gateway.Services;


public class GatewayService : IGatewayService
{
    private readonly ILoadBalancer _loadBalancer;

    private readonly IRequestBuilder _requestBuilder;

    private readonly IRequestProxy _requestProxy;

    private readonly ILogger<GatewayService> _logger;


    private readonly INodeManager _nodeManager;

    private readonly ICircuitBreaker _circuitBreaker;


    private readonly IMetricsService _metrics;


    private readonly IModelRouter _modelRouter;

    private readonly IModelParser _modelParser;


    private readonly IRequestQueue _requestQueue;


    private readonly IRetryPolicy _retryPolicy;


    private readonly IUsageQueue _usageQueue;

    private readonly IUsageParser _usageParser;


    private readonly IResponseCapture _responseCapture;


    private readonly GatewayMetricsCollector _gatewayMetrics;



    public GatewayService(
        ILoadBalancer loadBalancer,
        IRequestBuilder requestBuilder,
        IRequestProxy requestProxy,
        IRetryPolicy retryPolicy,
        INodeManager nodeManager,
        ICircuitBreaker circuitBreaker,
        IMetricsService metrics,
        IModelRouter modelRouter,
        IModelParser modelParser,
        IRequestQueue requestQueue,
        IUsageQueue usageQueue,
        IUsageParser usageParser,
        IResponseCapture responseCapture,
        GatewayMetricsCollector gatewayMetrics,
        ILogger<GatewayService> logger)
    {

        _loadBalancer = loadBalancer;

        _requestBuilder = requestBuilder;

        _requestProxy = requestProxy;

        _retryPolicy = retryPolicy;


        _nodeManager = nodeManager;

        _circuitBreaker = circuitBreaker;


        _metrics = metrics;


        _modelRouter = modelRouter;

        _modelParser = modelParser;


        _requestQueue = requestQueue;


        _usageQueue = usageQueue;

        _usageParser = usageParser;


        _responseCapture = responseCapture;


        _gatewayMetrics = gatewayMetrics;


        _logger = logger;

    }




    public async Task<HttpResponseMessage> ForwardAsync(
        HttpContext context,
        CancellationToken cancellationToken = default)
    {

        var model =
            await _modelParser.GetModelAsync(context);



        IReadOnlyList<GpuNode> candidateNodes =
            _modelRouter.GetCandidateNodes(
                model ?? string.Empty);


                if (candidateNodes.Count == 0)
                {
                    throw new NoHealthyNodeException();
                }


                var selectedNode =
                    _loadBalancer.SelectNode(
                        candidateNodes);


                if (selectedNode == null)
                {
                    throw new NoHealthyNodeException();
                }


                IReadOnlyList<GpuNode> nodes =
                    new[]
                    {
                selectedNode
                    };



        if (nodes.Count == 0)
        {
            throw new NoHealthyNodeException();
        }



        if (!_requestQueue.TryEnter())
        {
            throw new QueueCapacityExceededException();
        }



        _metrics.RecordRequest();

        _gatewayMetrics.RequestStarted();



        try
        {

            bool executedNode = false;



            foreach (var node in nodes)
            {

                if (!_circuitBreaker.CanExecute(node))
                {
                    _logger.LogWarning(
                        "Circuit breaker open for node {Node}",
                        node.Name);

                    continue;
                }



                executedNode = true;


                var stopwatch =
                    Stopwatch.StartNew();


                HttpRequestMessage? request = null;

                bool activeRequest = false;



                try
                {

                    _nodeManager.IncrementActiveRequests(
                        node.Name);


                    _metrics.IncrementActiveRequests();


                    activeRequest = true;



                    context.Request.EnableBuffering();


                    if (context.Request.Body.CanSeek)
                    {
                        context.Request.Body.Position = 0;
                    }



                    request =
                        await _requestBuilder.BuildAsync(
                            context,
                            node.BaseUrl,
                            cancellationToken);



                    var response =
                        await _requestProxy.SendAsync(
                            request,
                            cancellationToken);



                    if (!response.IsSuccessStatusCode)
                    {

                        _nodeManager.ReportFailure(
                            node.Name);


                        _circuitBreaker.RecordFailure(
                            node);


                        _metrics.RecordFailure(
                            node.Name);


                        _gatewayMetrics.RequestFailed();



                        if (_retryPolicy.ShouldRetry(
                            response.StatusCode))
                        {
                            response.Dispose();
                            continue;
                        }


                        return response;
                    }




                    var captured =
                        await _responseCapture.CaptureAsync(
                            response,
                            cancellationToken);




                    var usage =
                        _usageParser.Parse(
                            captured.Body);



                    if (usage.TotalTokens > 0)
                    {
                        _gatewayMetrics.RecordTokens(
                            usage.PromptTokens,
                            usage.CompletionTokens);
                    }



                    var latencyMs =
                        stopwatch.Elapsed.TotalMilliseconds;



                    _nodeManager.ReportSuccess(
                        node.Name);


                    _nodeManager.UpdateLatency(
                        node.Name,
                        latencyMs);



                    _circuitBreaker.RecordSuccess(
                        node);



                    _metrics.RecordSuccess(
                        latencyMs,
                        node.Name);



                    _gatewayMetrics.RequestSucceeded(
                        stopwatch.Elapsed.TotalSeconds,
                        model ?? string.Empty,
                        node.Name);




                    try
                    {

                        _usageQueue.Enqueue(
                            new UsageRecord
                            {

                                ApiKey =
                                    context.Items.TryGetValue(
                                        "ApiKey",
                                        out var key)

                                    ? key?.ToString() ?? string.Empty

                                    : string.Empty,


                                Model =
                                    model ?? string.Empty,


                                Endpoint =
                                    context.Request.Path.Value
                                    ?? string.Empty,


                                PromptTokens =
                                    usage.PromptTokens,


                                CompletionTokens =
                                    usage.CompletionTokens,


                                TotalTokens =
                                    usage.TotalTokens,


                                LatencyMs =
                                    latencyMs,


                                StatusCode =
                                    (int)captured.Response.StatusCode,


                                Node =
                                    node.Name
                            });

                    }
                    catch (Exception ex)
                    {

                        _logger.LogWarning(
                            ex,
                            "Usage enqueue failed.");

                    }





                    _logger.LogInformation(
                        "Request completed Node={Node} Model={Model} Latency={Latency}ms Tokens={Tokens}",
                        node.Name,
                        model,
                        latencyMs,
                        usage.TotalTokens);



                    return captured.Response;

                }


                catch (Exception ex)
                {

                    stopwatch.Stop();


                    _logger.LogError(
                        ex,
                        "Node {Node} failed",
                        node.Name);



                    _nodeManager.ReportFailure(
                        node.Name);



                    _circuitBreaker.RecordFailure(
                        node);



                    _metrics.RecordFailure(
                        node.Name);



                    _gatewayMetrics.RequestFailed();



                    if (!_retryPolicy.ShouldRetry(ex))
                    {
                        throw;
                    }

                }



                finally
                {

                    request?.Dispose();



                    if (activeRequest)
                    {

                        _nodeManager.DecrementActiveRequests(
                            node.Name);


                        _metrics.DecrementActiveRequests();

                    }

                }

            }



            if (!executedNode)
            {
                throw new CircuitOpenException(
                    "All nodes blocked by circuit breaker.");
            }



            throw new NoHealthyNodeException();

        }



        finally
        {

            _gatewayMetrics.RequestFinished();

            _requestQueue.Exit();

        }

    }
}