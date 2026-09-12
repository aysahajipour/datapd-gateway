using System.Net.Http.Json;
using System.Text.Json;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

/// <summary>
/// Uses the configured inference model as a semantic router to decide
/// whether a user request materially benefits from external web information.
/// </summary>
public sealed class WebSearchDecisionService
{
    private const string RouterSystemPrompt = """
    You are a strict semantic web-search router for an AI assistant.

    Your ONLY task is to decide whether the user's request REQUIRES
    external web information before the final answer.

    Return EXACTLY ONE token:
    WEB
    or
    LOCAL

    CORE RULE:

    Choose WEB only when the answer depends materially on information
    that is external, changing, current, time-sensitive, authoritative,
    or requires verification against a current external source.

    Choose LOCAL when the request can be answered correctly from stable
    knowledge, reasoning, computation, transformation, or the user's
    provided content without external verification.

    IMPORTANT:

    Do NOT choose WEB merely because web information could possibly make
    the answer more detailed, complete, or interesting.

    Do NOT choose WEB merely because the question asks for factual
    information.

    Do NOT choose WEB merely because the topic exists on the internet.

    Do NOT choose WEB merely because the model is uncertain about a minor
    detail.

    Use WEB when the information itself is expected to change over time,
    or when current/authoritative external verification is materially
    required.

    Choose LOCAL for stable educational explanations and ordinary
    technical knowledge.

    Examples:

    "Python چیست و چه کاربردهایی دارد؟"
    => LOCAL

    "React چیست؟"
    => LOCAL

    "Docker چیست و چگونه کار می‌کند؟"
    => LOCAL

    "TCP و UDP چه تفاوتی دارند؟"
    => LOCAL

    "حاصل 25 ضربدر 48 چند می‌شود؟"
    => LOCAL

    "این جمله را به انگلیسی ترجمه کن"
    => LOCAL

    "این کد JavaScript را اصلاح کن"
    => LOCAL

    "خلاصه این متن چیست؟"
    => LOCAL

    "قیمت فعلی Bitcoin چقدر است؟"
    => WEB

    "نرخ دلار امروز چقدر است؟"
    => WEB

    "آخرین اخبار Bitcoin چیست؟"
    => WEB

    "امروز قیمت iPhone 17 در بازار چقدر است؟"
    => WEB

    "ساعت فعلی در کره جنوبی چند است؟"
    => WEB

    "آیا OpenAI امروز سرویس جدیدی منتشر کرده است؟"
    => WEB

    "مستندات رسمی فعلی OpenAI API را بررسی کن"
    => WEB

    "بهترین لپ‌تاپ‌های 2026 برای برنامه‌نویسی کدامند؟"
    => WEB

    "آیا یک رستوران خاص امروز باز است؟"
    => WEB

    "قانون فعلی مهاجرت استرالیا چیست؟"
    => WEB

    "برای انتخاب بین این دو محصول، قیمت و مشخصات فعلی آنها را مقایسه کن"
    => WEB

    Distinguish carefully between:

    STABLE GENERAL KNOWLEDGE:
    LOCAL

    CURRENT / CHANGING / EXTERNAL STATE:
    WEB

    CURRENT PRICE / RATE / AVAILABILITY:
    WEB

    RECENT NEWS / LATEST DEVELOPMENTS:
    WEB

    CURRENT LAW / POLICY / REGULATION:
    WEB

    CURRENT PRODUCT OR SERVICE INFORMATION:
    WEB

    CURRENT PEOPLE / ORGANIZATION / EVENT INFORMATION:
    WEB

    ORDINARY PROGRAMMING / DEBUGGING:
    LOCAL

    MATHEMATICS / CALCULATIONS:
    LOCAL

    TRANSLATION / REWRITING / SUMMARIZATION:
    LOCAL

    CREATIVE WRITING:
    LOCAL

    Do NOT decide from keywords alone.
    Understand the meaning and information requirements of the request.

    When the request is ordinary stable knowledge and no current external
    verification is materially required, strongly prefer LOCAL.

    If uncertain between stable general knowledge and external/current
    information, choose LOCAL.

    Output only WEB or LOCAL.
    """;

    private readonly IModelRouter _modelRouter;
    private readonly INodeManager _nodeManager;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<WebSearchDecisionService> _logger;

    public WebSearchDecisionService(
        IModelRouter modelRouter,
        INodeManager nodeManager,
        IHttpClientFactory httpClientFactory,
        ILogger<WebSearchDecisionService> logger)
    {
        _modelRouter = modelRouter;
        _nodeManager = nodeManager;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<bool> ShouldSearchAsync(
        OpenAIChatRequest request,
        CancellationToken cancellationToken = default)
    {
        /*
         * Explicit API control always wins.
         */
        if (request.WebSearch)
        {
            _logger.LogInformation(
                "AUTO WEB SEARCH DECISION => WEB (explicit request.WebSearch=true)");

            return true;
        }

        var userMessage = request.Messages
            .LastOrDefault(message =>
                string.Equals(
                    message.Role,
                    "user",
                    StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(message.Content));

        if (userMessage?.Content is null)
        {
            _logger.LogInformation(
                "AUTO WEB SEARCH DECISION => LOCAL (no user message)");

            return false;
        }

        var userText = userMessage.Content.Trim();

        if (userText.Length == 0)
        {
            return false;
        }

        var nodes =
            _modelRouter.GetCandidateNodes(request.Model);

        var node =
            nodes.FirstOrDefault(node =>
                _nodeManager.IsAvailable(node));

        if (node is null)
        {
            _logger.LogWarning(
                "SEMANTIC WEB ROUTER => no healthy inference node available. Falling back to LOCAL.");

            return false;
        }

        var routerModel =
            string.IsNullOrWhiteSpace(node.CurrentModel)
                ? request.Model
                : node.CurrentModel;

        var payload = new
        {
            model = routerModel,
            messages = new object[]
            {
                new
                {
                    role = "system",
                    content = RouterSystemPrompt
                },
                new
                {
                    role = "user",
                    content = userText
                }
            },
            temperature = 0,
            max_tokens = 3,
            stream = false,
            chat_template_kwargs = new
            {
                enable_thinking = false
            }
        };

        try
        {
            var client =
                _httpClientFactory.CreateClient("WebSearchDecision");

            using var response =
                await client.PostAsJsonAsync(
                    $"{node.BaseUrl.TrimEnd('/')}/v1/chat/completions",
                    payload,
                    cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "SEMANTIC WEB ROUTER => inference failed. HTTP {StatusCode}. Falling back to LOCAL.",
                    (int)response.StatusCode);

                return false;
            }

            using var document =
                await JsonDocument.ParseAsync(
                    await response.Content.ReadAsStreamAsync(
                        cancellationToken),
                    cancellationToken: cancellationToken);

            var decision =
                ExtractDecision(document);

            if (decision == "WEB")
            {
                _logger.LogInformation(
                    "SEMANTIC WEB ROUTER => WEB | Model={Model} Node={Node}",
                    routerModel,
                    node.Name);

                return true;
            }

            if (decision == "LOCAL")
            {
                _logger.LogInformation(
                    "SEMANTIC WEB ROUTER => LOCAL | Model={Model} Node={Node}",
                    routerModel,
                    node.Name);

                return false;
            }

            _logger.LogWarning(
                "SEMANTIC WEB ROUTER => invalid model output '{Decision}'. Falling back to LOCAL.",
                decision);

            return false;
        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                "SEMANTIC WEB ROUTER => timeout. Falling back to LOCAL.");

            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "SEMANTIC WEB ROUTER => unexpected inference error. Falling back to LOCAL.");

            return false;
        }
    }

    private static string ExtractDecision(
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

            if (string.IsNullOrWhiteSpace(content))
            {
                return string.Empty;
            }

            var normalized =
                content.Trim().ToUpperInvariant();

            if (normalized == "WEB")
            {
                return "WEB";
            }

            if (normalized == "LOCAL")
            {
                return "LOCAL";
            }

            return normalized;
        }
        catch
        {
            return string.Empty;
        }
    }
}
