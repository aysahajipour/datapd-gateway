using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;

public class ModelRouter : IModelRouter
{

    private readonly INodeManager _nodeManager;
    private readonly ModelRoutingOptions _options;
    private readonly ILogger<ModelRouter> _logger;



    public ModelRouter(
        INodeManager nodeManager,
        IOptions<ModelRoutingOptions> options,
        ILogger<ModelRouter> logger)
    {
        _nodeManager = nodeManager;
        _options = options.Value;
        _logger = logger;
    }



    public IReadOnlyList<GpuNode> GetCandidateNodes(
        string model)
    {

        if (string.IsNullOrWhiteSpace(model))
        {
            _logger.LogWarning(
                "Model name is empty.");

            return Array.Empty<GpuNode>();
        }



        //--------------------------------------------------
        // Resolve Model Alias
        //--------------------------------------------------

        if (_options.Aliases != null &&
            _options.Aliases.TryGetValue(
                model,
                out var aliasModel))
        {
            _logger.LogDebug(
                "Model alias resolved {Old} => {New}",
                model,
                aliasModel);

            model = aliasModel;
        }




        //--------------------------------------------------
        // Get Healthy Nodes
        //--------------------------------------------------

        var nodes =
            _nodeManager
            .GetHealthyNodes()
            .ToList();

        foreach (var node in nodes)
        {
            _logger.LogDebug(
                "NODE => Name:{Name}, Model:{Model}, Healthy:{Healthy}",
                node.Name,
                node.CurrentModel,
                node.IsHealthy);
        }

        if (nodes.Count == 0)
        {
            _logger.LogWarning(
                "No healthy GPU nodes available.");

            return Array.Empty<GpuNode>();
        }





        //--------------------------------------------------
        // Match Requested Model
        //--------------------------------------------------

        var matchedNodes =
            nodes
            .Where(node =>
            {

                var nodeModel =
                    node.CurrentModel;



                var match =
                    string.Equals(
                        nodeModel,
                        model,
                        StringComparison.OrdinalIgnoreCase);



                if (!match)
                {
                    _logger.LogDebug(
                        "Node {Node} skipped. LoadedModel={LoadedModel}, Requested={RequestedModel}",
                        node.Name,
                        nodeModel,
                        model);
                }



                return match;

            })
            .ToList();






        //--------------------------------------------------
        // Single Node Fallback
        //--------------------------------------------------

        if (matchedNodes.Count == 0)
        {
            _logger.LogWarning(
                "Requested model {Model} not found.",
                model);

            return Array.Empty<GpuNode>();
        }






        _logger.LogDebug(
            "Model {Model} routed to {Count} nodes",
            model,
            matchedNodes.Count);



        return matchedNodes;
    }
}