using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Models;

namespace DataPdAI.Gateway.Services;

public sealed class WebSearchQueryService : IWebSearchQueryService
{
    private const int MaxQueryLength = 240;
    private const int MaxTokens = 80;

    private const string QuerySystemPrompt = """
You are the semantic search-query extractor for an AI assistant.

Your job is to convert the user's complete request into the shortest,
most useful search query that represents the actual information they want
to retrieve from the web.

The user's message may contain:
- instructions about using the web
- instructions about citing sources
- instructions about answer format
- instructions about language
- instructions about using only web sources
- politeness or conversational wrappers

IGNORE those instructions when constructing the search query.

Extract ONLY the underlying information need.

Examples:

User:
"طبق اطلاعاتی که از وب پیدا می‌کنی، قیمت فعلی Bitcoin به دلار چقدر است؟
فقط بر اساس منابع وب پاسخ بده و منبع را ذکر کن."

Query:
"قیمت فعلی Bitcoin به دلار"

User:
"Search the web and tell me the latest Windows 11 release.
Please cite your sources."

Query:
"latest Windows 11 release"

User:
"According to current information online, who is the CEO of OpenAI?
Mention the source."

Query:
"current CEO of OpenAI"

User:
"قیمت آیفون 17 پرو در ایران الان چنده؟ منابع رو هم بگو"

Query:
"قیمت فعلی iPhone 17 Pro در ایران"

Rules:
1. Return ONLY valid JSON.
2. Do not use markdown.
3. Do not use code fences.
4. Do not explain your answer.
5. The "query" field must contain only the information need.
6. Remove web-search instructions and citation instructions.
7. Preserve important entities, names, products, locations, dates and time constraints.
8. Preserve "latest", "current", "today", "now" and equivalent temporal meaning when relevant.
9. Do not invent information that is not present in the user message.
10. Keep the query concise.
11. Confidence must be a number between 0 and 1.

Required JSON format:

{"query":"...","confidence":0.0}
""";

    private readonly IModelRouter _modelRouter;
    private readonly INodeManager _nodeManager;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<WebSearchQueryService> _logger;

    public WebSearchQueryService(
        IModelRouter modelRouter,
        INodeManager nodeManager,
        IHttpClientFactory httpClientFactory,
        ILogger<WebSearchQueryService> logger)
    {
        _modelRouter = modelRouter;
        _nodeManager = nodeManager;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<WebSearchQueryResult> ExtractAsync(
        string userMessage,
        string model,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userMessage))
        {
            return Fallback(
                userMessage ?? string.Empty,
                "empty user message");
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
                "SEMANTIC WEB QUERY => no available inference node. Using fallback.");

            return Fallback(
                userText,
                "no available inference node");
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
                    content = QuerySystemPrompt
                },
                new
                {
                    role = "user",
                    content = userText
                }
            },

            temperature = 0,
            max_tokens = MaxTokens,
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
                    "WebSearchQuery");

            using var response =
                await client.PostAsJsonAsync(
                    $"{node.BaseUrl.TrimEnd('/')}/v1/chat/completions",
                    payload,
                    cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "SEMANTIC WEB QUERY => inference failed. HTTP {StatusCode}. Using fallback.",
                    (int)response.StatusCode);

                return Fallback(
                    userText,
                    "inference failure");
            }

            using var document =
                await JsonDocument.ParseAsync(
                    await response.Content.ReadAsStreamAsync(
                        cancellationToken),
                    cancellationToken: cancellationToken);

            var extracted =
                ExtractJson(document);

            if (extracted is null)
            {
                _logger.LogWarning(
                    "SEMANTIC WEB QUERY => invalid JSON output. Using fallback.");

                return Fallback(
                    userText,
                    "invalid model JSON");
            }

            var query =
                extracted.Value.Query.Trim();

            var confidence =
                Math.Clamp(
                    extracted.Value.Confidence,
                    0,
                    1);

            if (!ValidateQuery(
                    query,
                    userText))
            {
                _logger.LogWarning(
                    "SEMANTIC WEB QUERY => validation failed. ModelQuery={Query}. Using fallback.",
                    query);

                return Fallback(
                    userText,
                    "validation failure");
            }

            _logger.LogInformation(
                "SEMANTIC WEB QUERY => Query={Query} Confidence={Confidence} Model={Model} Node={Node}",
                query,
                confidence,
                routerModel,
                node.Name);

            return new WebSearchQueryResult
            {
                Query = query,
                Confidence = confidence,
                UsedFallback = false
            };
        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                "SEMANTIC WEB QUERY => timeout. Using fallback.");

            return Fallback(
                userText,
                "timeout");
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "SEMANTIC WEB QUERY => unexpected error. Using fallback.");

            return Fallback(
                userText,
                "unexpected error");
        }
    }

    private static (string Query, double Confidence)? ExtractJson(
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
                return null;

            var cleaned =
                content.Trim();

            if (cleaned.StartsWith("```"))
            {
                cleaned =
                    Regex.Replace(
                        cleaned,
                        @"^```(?:json)?\s*|\s*```$",
                        "",
                        RegexOptions.IgnoreCase)
                    .Trim();
            }

            var jsonStart =
                cleaned.IndexOf('{');

            var jsonEnd =
                cleaned.LastIndexOf('}');

            if (jsonStart < 0 ||
                jsonEnd <= jsonStart)
            {
                return null;
            }

            cleaned =
                cleaned[
                    jsonStart..
                    (jsonEnd + 1)];

            using var parsed =
                JsonDocument.Parse(cleaned);

            var root =
                parsed.RootElement;

            if (!root.TryGetProperty(
                    "query",
                    out var queryElement))
            {
                return null;
            }

            var query =
                queryElement.GetString();

            if (string.IsNullOrWhiteSpace(query))
                return null;

            var confidence = 0.0;

            if (root.TryGetProperty(
                    "confidence",
                    out var confidenceElement))
            {
                if (confidenceElement.ValueKind ==
                    JsonValueKind.Number)
                {
                    confidence =
                        confidenceElement.GetDouble();
                }
            }

            return (
                query.Trim(),
                confidence);
        }
        catch
        {
            return null;
        }
    }

    private static bool ValidateQuery(
        string query,
        string original)
    {
        if (string.IsNullOrWhiteSpace(query))
            return false;

        if (query.Length > MaxQueryLength)
            return false;

        if (query.Length < 2)
            return false;

        if (LooksLikeInstructionOnlyText(query))
            return false;

        if (!HasSemanticOverlap(query, original))
            return false;

        return true;
    }

    private static bool LooksLikeInstructionOnlyText(
        string query)
    {
        var normalized =
            query.Trim().ToLowerInvariant();

        var instructionPatterns = new[]
        {
            "منبع را ذکر کن",
            "منابع را ذکر کن",
            "منبع را بگو",
            "منابع را بگو",
            "فقط بر اساس منابع وب",
            "فقط بر اساس اطلاعات وب",
            "جستجو کن",
            "در وب جستجو کن",
            "search the web",
            "search the internet",
            "cite sources",
            "cite the source",
            "mention the source",
            "provide sources"
        };

        return instructionPatterns.Any(
            pattern => normalized == pattern);
    }

    private static bool HasSemanticOverlap(
        string query,
        string original)
    {
        var queryTokens =
            Tokenize(query);

        var originalTokens =
            Tokenize(original);

        if (queryTokens.Count == 0 ||
            originalTokens.Count == 0)
        {
            return false;
        }

        var overlap =
            queryTokens.Count(
                token => originalTokens.Contains(token));

        if (overlap >= 1)
            return true;

        return false;
    }

    private static HashSet<string> Tokenize(
        string text)
    {
        return Regex
            .Matches(
                text.ToLowerInvariant(),
                @"[\p{L}\p{N}][\p{L}\p{N}\-_\.]*")
            .Select(match => match.Value)
            .Where(token => token.Length >= 2)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static WebSearchQueryResult Fallback(
        string original,
        string reason)
    {
        var query =
            DeterministicFallback(original);

        return new WebSearchQueryResult
        {
            Query = query,
            Confidence = 0,
            UsedFallback = true
        };
    }

    private static string DeterministicFallback(
        string input)
    {
        var query =
            input.Trim();

        var wrappers = new[]
        {
            "طبق اطلاعاتی که از وب پیدا می‌کنی،",
            "طبق اطلاعاتی که از وب پیدا میکنی،",
            "طبق اطلاعاتی که از وب پیدا می‌کنید،",
            "طبق اطلاعاتی که از وب پیدا میکنید،",
            "بر اساس اطلاعاتی که از وب پیدا می‌کنی،",
            "بر اساس اطلاعاتی که از وب پیدا میکنی،",
            "بر اساس اطلاعاتی که از وب پیدا می‌کنید،",
            "بر اساس اطلاعاتی که از وب پیدا میکنید،",
            "طبق اطلاعات وب،",
            "بر اساس اطلاعات وب،",
            "طبق اطلاعاتی که از اینترنت پیدا می‌کنی،",
            "طبق اطلاعاتی که از اینترنت پیدا میکنی،",
            "بر اساس اطلاعاتی که از اینترنت پیدا می‌کنی،",
            "بر اساس اطلاعاتی که از اینترنت پیدا میکنی،",
            "according to information you find on the web,",
            "based on information you find on the web,",
            "according to web information,",
            "based on web information,"
        };

        foreach (var wrapper in wrappers)
        {
            if (query.StartsWith(
                    wrapper,
                    StringComparison.OrdinalIgnoreCase))
            {
                query =
                    query[wrapper.Length..]
                        .TrimStart();

                break;
            }
        }

        var instructionPatterns = new[]
        {
            @"\s*فقط\s+بر\s+اساس\s+منابع\s+وب.*$",
            @"\s*فقط\s+بر\s+اساس\s+اطلاعات\s+وب.*$",
            @"\s*منابع?\s+را\s+(?:ذکر|بگو|اعلام)\s+کن.*$",
            @"\s*منبع\s+(?:را\s+)?(?:ذکر|بگو|اعلام)\s+کن.*$",
            @"\s*cite\s+(?:the\s+)?sources?.*$",
            @"\s*mention\s+(?:the\s+)?sources?.*$",
            @"\s*provide\s+(?:the\s+)?sources?.*$"
        };

        foreach (var pattern in instructionPatterns)
        {
            query =
                Regex.Replace(
                    query,
                    pattern,
                    "",
                    RegexOptions.IgnoreCase);
        }

        query =
            Regex.Replace(
                query,
                @"\s{2,}",
                " ")
            .Trim();

        if (query.Length > MaxQueryLength)
        {
            query =
                query[..MaxQueryLength].Trim();
        }

        return query;
    }
}
