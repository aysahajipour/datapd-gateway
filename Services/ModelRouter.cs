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
            _logger.LogWarning(
                "Model name is empty.");

            return Array.Empty<GpuNode>();
        }






        // Resolve model aliases

        if (_options.Aliases != null &&
            _options.Aliases.TryGetValue(
                model,
                out var alias))
        {

            _logger.LogInformation(
                "Model alias resolved {Original} => {Alias}",
                model,
                alias);


            model = alias;
        }







        var healthyNodes =
            _nodeManager
                .GetHealthyNodes();




        if (healthyNodes.Count == 0)
        {

            _logger.LogWarning(
                "No healthy nodes available for model {Model}",
                model);


            return Array.Empty<GpuNode>();
        }








        foreach (var node in healthyNodes)
        {
            _logger.LogInformation(
                "Checking node {Node}. CurrentModel={CurrentModel}",
                node.Name,
                node.CurrentModel ?? "none");
        }








        var matchedNodes =
            healthyNodes
            .Where(node =>
            {

                // Node has no model restriction
                if (string.IsNullOrWhiteSpace(
                    node.CurrentModel))
                {
                    return true;
                }



                return string.Equals(
                    node.CurrentModel,
                    model,
                    StringComparison.OrdinalIgnoreCase);

            })
            .ToList();









        if (matchedNodes.Count == 0)
        {

            _logger.LogWarning(
                "No node supports requested model {Model}",
                model);


            return Array.Empty<GpuNode>();

        }








        _logger.LogInformation(
            "Model {Model} routed to {Count} nodes",
            model,
            matchedNodes.Count);




        return matchedNodes;
    }

}