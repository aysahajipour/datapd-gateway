using System.Diagnostics;
using DataPdAI.Gateway.Exceptions;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Metrics;
using DataPdAI.Gateway.Models;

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




        var candidateNodes =
            _modelRouter.GetCandidateNodes(
                model ?? string.Empty);




        foreach (var node in candidateNodes)
        {
            _logger.LogInformation(
                "Candidate Node => {Node} Healthy={Healthy} Model={Model}",
                node.Name,
                node.IsHealthy,
                node.CurrentModel);
        }




        if (candidateNodes.Count == 0)
        {
            throw new NoHealthyNodeException();
        }





        foreach (var node in candidateNodes)
        {
            _logger.LogWarning(
                "NODE AVAILABILITY DEBUG => Node={Node} Healthy={Healthy} Circuit={Circuit} Active={Active} Max={Max} Available={Available} CanExecute={CanExecute}",
                node.Name,
                node.IsHealthy,
                node.CircuitState,
                node.ActiveRequests,
                node.MaxConcurrentRequests,
                _nodeManager.IsAvailable(node),
                _circuitBreaker.CanExecute(node));
        }

        var routingNodes =
            candidateNodes
                .Where(node =>
                    node.IsHealthy &&
                    _nodeManager.IsAvailable(node) &&
                    _circuitBreaker.CanExecute(node))
                .ToList();


        if (routingNodes.Count == 0)
        {
            _logger.LogWarning(
                "Requested model {Model} exists but no healthy node available.",
                model);

            throw new NoHealthyNodeException();
        }





        var selectedNode =
            _loadBalancer.SelectNode(
                routingNodes);





        if (selectedNode == null)
        {
            throw new NoHealthyNodeException();
        }





        var nodes =
            new List<GpuNode>();


        nodes.Add(selectedNode);




        foreach (var node in routingNodes)
        {
            if (node.Name != selectedNode.Name)
            {
                nodes.Add(node);
            }
        }





        if (!_requestQueue.TryEnter())
        {
            throw new QueueCapacityExceededException();
        }




        _metrics.RecordRequest();

        _gatewayMetrics.RequestStarted();
        var streamOwnsCapacity = false;




        try
        {

            bool executedNode = false;



            foreach (var node in nodes)
            {

                if (!_circuitBreaker.CanExecute(node))
                {
                    _logger.LogWarning(
                        "Circuit open for node {Node}",
                        node.Name);

                    continue;
                }



                executedNode = true;



                Stopwatch stopwatch =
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
                            node.CurrentModel,
                            cancellationToken);






                    _logger.LogInformation(
                        "Proxying request to {Node} => {Url}",
                        node.Name,
                        node.BaseUrl);






                    var response =
                        await _requestProxy.SendAsync(
                            request,
                            cancellationToken);






                    if (!response.IsSuccessStatusCode)
                    {

                        _logger.LogWarning(
                            "Node {Node} returned {Status}",
                            node.Name,
                            response.StatusCode);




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






                    var isEventStream =
                        response.Content.Headers.ContentType?.MediaType?
                            .Contains("event-stream", StringComparison.OrdinalIgnoreCase)
                        == true;

                    if (isEventStream)
                    {
                        context.Items[GatewayStreamForwardState.ItemKey] =
                            new GatewayStreamForwardState
                            {
                                Model = model ?? string.Empty,
                                Node = node.Name,
                                Endpoint = context.Request.Path.Value ?? string.Empty,
                                RequestId = context.TraceIdentifier,
                                ClientName =
                                    context.Request.Headers["User-Agent"].FirstOrDefault()
                                    ?? string.Empty,
                                StatusCode = (int)response.StatusCode,
                                OnCompleted = () =>
                                {
                        var streamLatencyMs = stopwatch.Elapsed.TotalMilliseconds;
                        _nodeManager.ReportSuccess(node.Name);
                        _nodeManager.UpdateLatency(node.Name, streamLatencyMs);
                        _circuitBreaker.RecordSuccess(node);
                        _metrics.RecordSuccess(streamLatencyMs, node.Name);
                        _gatewayMetrics.RequestSucceeded(
                            stopwatch.Elapsed.TotalSeconds,
                            model ?? string.Empty,
                            node.Name);

                                },
                                Stopwatch = stopwatch
                            };

                        _logger.LogInformation(
                            "Streaming from Node={Node} without buffering the upstream body",
                            node.Name);

                        response.Content = new DataPdAI.Gateway.Streaming.StreamLifetimeContent(response.Content, () =>
                        {
                            _nodeManager.DecrementActiveRequests(node.Name);
                            _metrics.DecrementActiveRequests();
                            _gatewayMetrics.RequestFinished();
                            _requestQueue.Exit();
                        });
                        activeRequest = false;
                        streamOwnsCapacity = true;

                        return response;
                    }

                    var captured =
                        await _responseCapture.CaptureAsync(
                            response,
                            cancellationToken);





                    var usage =
                        _usageParser.Parse(
                            captured.Body);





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
                                    node.Name,


                                ClientName =
                                    context.Request.Headers["User-Agent"]
                                        .FirstOrDefault()
                                    ?? string.Empty,


                                IsStreaming =
                                    context.Request.Query["stream"]
                                        .FirstOrDefault()
                                        ?.Equals(
                                            "true",
                                            StringComparison.OrdinalIgnoreCase)
                                    ?? false,


                                RequestId =
                                    context.TraceIdentifier,


                                ErrorMessage =
                                    string.Empty
                            });
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(
                            ex,
                            "Usage enqueue failed");
                    }





                    _logger.LogInformation(
                        "Completed Node={Node} Tokens={Tokens}",
                        node.Name,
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

            if (!streamOwnsCapacity)
            {
                _gatewayMetrics.RequestFinished();
                _requestQueue.Exit();
            }

        }

    }
}
