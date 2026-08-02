using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Services;


public sealed class ModelRouter : IModelRouter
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
            return Array.Empty<GpuNode>();
        }




        // Alias handling

        if (_options.Aliases != null &&
            _options.Aliases.TryGetValue(
                model,
                out var alias))
        {
            model = alias;
        }





        var allNodes =
            _nodeManager
            .GetAllNodes()
            .ToList();





        // Exact model nodes

        var exactNodes =
            allNodes
            .Where(node =>
                string.Equals(
                    node.CurrentModel,
                    model,
                    StringComparison.OrdinalIgnoreCase))
            .ToList();






        // Healthy exact model nodes

        var healthyExactNodes =
            exactNodes
            .Where(node =>
                _nodeManager.IsAvailable(node))
            .OrderByDescending(node =>
                node.Weight)
            .ToList();






        if (healthyExactNodes.Count > 0)
        {

            foreach (var node in healthyExactNodes)
            {
                _logger.LogInformation(
                    "Exact model candidate => {Node} Model={Model}",
                    node.Name,
                    node.CurrentModel);
            }


            return healthyExactNodes;
        }







        // Fallback nodes

        var fallbackNodes =
            allNodes
            .Where(node =>
                _nodeManager.IsAvailable(node))
            .OrderByDescending(node =>
                node.Weight)
            .ToList();







        if (fallbackNodes.Count == 0)
        {
            _logger.LogWarning(
                "No healthy nodes available for model {Model}",
                model);


            return Array.Empty<GpuNode>();
        }








        if (exactNodes.Count > 0)
        {
            _logger.LogWarning(
                "Exact model {Model} unavailable. Using fallback nodes.",
                model);
        }
        else
        {
            _logger.LogWarning(
                "Model {Model} not found. Using fallback nodes.",
                model);
        }






        foreach (var node in fallbackNodes)
        {
            _logger.LogInformation(
                "Fallback candidate => {Node} Model={Model}",
                node.Name,
                node.CurrentModel);
        }





        return fallbackNodes;
    }
}