using System.Text.Json;
using DataPdAI.Gateway.Interfaces;

namespace DataPdAI.Gateway.Services;

public sealed class ModelRegistry : IModelRegistry
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly INodeManager _nodeManager;
    private readonly ILogger<ModelRegistry> _logger;

    public ModelRegistry(
        IHttpClientFactory httpClientFactory,
        INodeManager nodeManager,
        ILogger<ModelRegistry> logger)
    {
        _httpClientFactory = httpClientFactory;
        _nodeManager = nodeManager;
        _logger = logger;
    }

    public async Task<IReadOnlyList<object>> GetModelsAsync(
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("========== MODEL REGISTRY ==========");

        var result = new List<object>();

        var discoveredModels =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var client =
            _httpClientFactory.CreateClient("NodeClient");

        var nodes =
            _nodeManager.GetAllNodes();

        _logger.LogInformation(
            "Found {Count} configured nodes.",
            nodes.Count);

        foreach (var node in nodes)
        {
            try
            {
                _logger.LogInformation(
                    "Querying node '{Node}' -> {Url}",
                    node.Name,
                    node.BaseUrl);

                using var response =
                    await client.GetAsync(
                        $"{node.BaseUrl}/v1/models",
                        cancellationToken);

                _logger.LogInformation(
                    "Node {Node} returned {Status}",
                    node.Name,
                    response.StatusCode);

                response.EnsureSuccessStatusCode();

                await using var stream =
                    await response.Content.ReadAsStreamAsync(
                        cancellationToken);

                using var document =
                    await JsonDocument.ParseAsync(
                        stream,
                        cancellationToken: cancellationToken);

                if (!document.RootElement.TryGetProperty(
                        "data",
                        out var models))
                {
                    _logger.LogWarning(
                        "Node {Node} returned invalid models response.",
                        node.Name);

                    continue;
                }

                foreach (var model in models.EnumerateArray())
                {
                    if (!model.TryGetProperty(
                            "id",
                            out var idProperty))
                    {
                        continue;
                    }

                    var modelId =
                        idProperty.GetString();

                    if (string.IsNullOrWhiteSpace(modelId))
                    {
                        continue;
                    }

                    if (!discoveredModels.Add(modelId))
                    {
                        continue;
                    }

                    result.Add(new
                    {
                        id = modelId,
                        @object = "model",
                        created = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                        owned_by = "DataPdAI",
                        backend = "vLLM",
                        node = node.Name,
                        status = "available",
                        capabilities = new[]
                        {
                            "chat",
                            "streaming"
                        },
                        permission = Array.Empty<object>()
                    });

                    _logger.LogInformation(
                        "Registered model {Model}",
                        modelId);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "FAILED loading models from node {Node}",
                    node.Name);

                continue;
            }
        }

        if (result.Count == 0)
        {
            foreach (var node in nodes)
            {
                if (string.IsNullOrWhiteSpace(node.CurrentModel))
                    continue;

                if (!discoveredModels.Add(node.CurrentModel))
                    continue;

                result.Add(new
                {
                    id = node.CurrentModel,
                    @object = "model",
                    created = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    owned_by = "DataPdAI",
                    backend = "configured",
                    node = node.Name,
                    status = node.IsHealthy ? "configured" : "unavailable",
                    capabilities = new[] { "chat", "streaming" },
                    permission = Array.Empty<object>()
                });
            }
        }

        _logger.LogInformation(
            "Loaded {Count} models.",
            result.Count);

        return result;
    }
}