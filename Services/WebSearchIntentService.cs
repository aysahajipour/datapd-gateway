using System.Net.Http.Json;
using System.Text.Json;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

public sealed class WebSearchIntentService
{
    private const string IntentSystemPrompt = """
You are the semantic web-search intent classifier for an AI assistant.

Your job is to understand WHAT KIND of external information the user needs.

Return EXACTLY ONE token from this list:

GENERAL
CURRENT_VALUE
NEWS
OFFICIAL
RECOMMENDATION

Definitions:

GENERAL
Use when the user needs ordinary factual information from the web,
but the request is not specifically about a current value, news,
official/first-party information, or a recommendation.

CURRENT_VALUE
Use when the user wants a value or state that can change over time,
including:
- prices
- exchange rates
- cryptocurrency prices
- stock prices
- product prices
- availability
- weather conditions
- live statistics
- current counts or measurements
- current status
- other time-sensitive numerical or state information

NEWS
Use when the primary purpose is to find:
- news
- recent events
- breaking developments
- latest reports or coverage
- what happened recently
- ongoing developments reported by news sources

OFFICIAL
Use when the user specifically needs authoritative first-party
information from an official organization, company, government,
documentation site, or other primary source.

Examples:
- official OpenAI API documentation
- official Microsoft announcement
- official government requirements
- official product documentation

RECOMMENDATION
Use when the user is asking for:
- recommendations
- best options
- comparisons intended to choose something
- products, services, restaurants, tools, courses, or similar options
where current external information materially affects the recommendation.

IMPORTANT RULES:

1. Decide based on the meaning of the complete request.
2. Do NOT classify based merely on individual keywords.
3. "current", "latest", "today", "now", and similar words do not
   automatically mean NEWS.
4. A request for a current price, rate, value, availability, or status
   is CURRENT_VALUE, even if it contains words such as "current" or "latest".
5. A request for recent events or reporting is NEWS.
6. If the user explicitly asks for an official or first-party source,
   use OFFICIAL.
7. If the user asks which option is best or what they should choose,
   use RECOMMENDATION.
8. If multiple categories seem possible, choose the category that best
   describes the PRIMARY information need.
9. Return ONLY the token. No explanation. No punctuation.
""";

    private readonly IModelRouter _modelRouter;
    private readonly INodeManager _nodeManager;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<WebSearchIntentService> _logger;

    public WebSearchIntentService(
        IModelRouter modelRouter,
        INodeManager nodeManager,
        IHttpClientFactory httpClientFactory,
        ILogger<WebSearchIntentService> logger)
    {
        _modelRouter = modelRouter;
        _nodeManager = nodeManager;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<WebSearchIntent> ClassifyAsync(
        string userMessage,
        string model,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userMessage))
        {
            return WebSearchIntent.General;
        }

        var userText = userMessage.Trim();

        var nodes =
            _modelRouter.GetCandidateNodes(model);

        var node =
            nodes.FirstOrDefault(
                candidate => _nodeManager.IsAvailable(candidate));

        if (node is null)
        {
            _logger.LogWarning(
                "SEMANTIC WEB INTENT => no available inference node. Falling back to GENERAL.");

            return WebSearchIntent.General;
        }

        var routerModel =
            string.IsNullOrWhiteSpace(node.CurrentModel)
                ? model
                : node.CurrentModel;

        var payload = new
        {
            model = routerModel,

            messages = new object[]
            {
                new
                {
                    role = "system",
                    content = IntentSystemPrompt
                },
                new
                {
                    role = "user",
                    content = userText
                }
            },

            temperature = 0,
            max_tokens = 4,
            stream = false,

            chat_template_kwargs = new
            {
                enable_thinking = false
            }
        };

        try
        {
            var client =
                _httpClientFactory.CreateClient(
                    "WebSearchDecision");

            using var response =
                await client.PostAsJsonAsync(
                    $"{node.BaseUrl.TrimEnd('/')}/v1/chat/completions",
                    payload,
                    cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "SEMANTIC WEB INTENT => inference failed. HTTP {StatusCode}. Falling back to GENERAL.",
                    (int)response.StatusCode);

                return WebSearchIntent.General;
            }

            using var document =
                await JsonDocument.ParseAsync(
                    await response.Content.ReadAsStreamAsync(
                        cancellationToken),
                    cancellationToken: cancellationToken);

            var output =
                ExtractOutput(document);

            var intent =
                ParseIntent(output);

            _logger.LogInformation(
                "SEMANTIC WEB INTENT => {Intent} | Model={Model} Node={Node}",
                intent,
                routerModel,
                node.Name);

            return intent;
        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                "SEMANTIC WEB INTENT => timeout. Falling back to GENERAL.");

            return WebSearchIntent.General;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "SEMANTIC WEB INTENT => unexpected inference error. Falling back to GENERAL.");

            return WebSearchIntent.General;
        }
    }

    private static string ExtractOutput(
        JsonDocument document)
    {
        try
        {
            var content =
                document.RootElement
                    .GetProperty("choices")[0]
                    .GetProperty("message")
                    .GetProperty("content")
                    .GetString();

            return content?.Trim() ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static WebSearchIntent ParseIntent(
        string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return WebSearchIntent.General;
        }

        var normalized =
            output.Trim().ToUpperInvariant();

        if (normalized.Contains("CURRENT_VALUE"))
        {
            return WebSearchIntent.CurrentValue;
        }

        if (normalized.Contains("RECOMMENDATION"))
        {
            return WebSearchIntent.Recommendation;
        }

        if (normalized.Contains("OFFICIAL"))
        {
            return WebSearchIntent.Official;
        }

        if (normalized.Contains("NEWS"))
        {
            return WebSearchIntent.News;
        }

        if (normalized.Contains("GENERAL"))
        {
            return WebSearchIntent.General;
        }

        return WebSearchIntent.General;
    }
}
