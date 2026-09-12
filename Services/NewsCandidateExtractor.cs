using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace DataPdAI.Gateway.Services;

public sealed class NewsCandidate
{
    public string SourceTitle { get; init; } = string.Empty;
    public string SourceUrl { get; init; } = string.Empty;
    public string SourceEngine { get; init; } = string.Empty;
    public string Headline { get; init; } = string.Empty;
    public string TimeText { get; init; } = string.Empty;
    public int SourceIndex { get; init; }
    public int Score { get; set; }

    // v12: normalized publication time used for deterministic recency ranking.
    public DateTimeOffset? PublishedAt { get; init; }

    // v12: deterministic recency score derived from PublishedAt.
    public int RecencyScore { get; init; }
}

public static class NewsCandidateExtractor
{
    private static readonly Regex RelativeTimeRegex = new(
        @"^(?:حدود\s*)?\d+\s*(?:دقیقه|ساعت|روز)\s*(?:قبل)?$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex PersianDateRegex = new(
        @"^(?:شنبه|یکشنبه|دوشنبه|سه‌شنبه|چهارشنبه|پنجشنبه|جمعه)?\s*"
        + @"(?:فروردین|اردیبهشت|خرداد|تیر|مرداد|شهریور|مهر|آبان|آذر|دی|بهمن|اسفند)"
        + @"\s+\d{1,2}(?:,\s*|\s+)\d{4}(?:\s*\|\s*\d{1,2}:\d{2})?$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex GregorianDateRegex = new(
        @"^(?:\d{1,2}[/-]\d{1,2}[/-]\d{4}"
        + @"|\d{4}[/-]\d{1,2}[/-]\d{1,2}"
        + @"|(?:Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)[a-z]*\s+\d{1,2}(?:,\s*|\s+)\d{4})",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly string[] PersianMonths =
    [
        "فروردین",
        "اردیبهشت",
        "خرداد",
        "تیر",
        "مرداد",
        "شهریور",
        "مهر",
        "آبان",
        "آذر",
        "دی",
        "بهمن",
        "اسفند"
    ];

    private static readonly string[] PromotionalSignals =
    [
        "رایگان",
        "ثبت‌نام",
        "ثبت نام",
        "هدیه",
        "قرعه‌کشی",
        "قرعه کشی",
        "جایزه",
        "بونوس",
        "کد تخفیف",
        "تخفیف ویژه",
        "free",
        "signup",
        "sign up",
        "bonus",
        "giveaway"
    ];

    private static readonly string[] NonNewsSignals =
    [
        "تحلیل تکنیکال",
        "تحلیل بیت کوین",
        "تحلیل ارز",
        "پیش‌بینی",
        "پیش بینی",
        "forecast",
        "prediction",
        "technical analysis",
        "قیمت بیت کوین",
        "قیمت لحظه‌ای",
        "قیمت لحظه ای",
        "خرید بیت کوین",
        "فروش بیت کوین",
        "خرید و فروش",
        "آموزش",
        "راهنما",
        "چگونه بخریم",
        "چگونه خرید",
        "how to buy",
        "price"
    ];

    private static readonly string[] NewsSignals =
    [
        "خبر",
        "اخبار",
        "اعلام",
        "اعلام کرد",
        "اعلام شد",
        "گزارش",
        "هشدار",
        "تصمیم",
        "تصمیم گرفت",
        "تصویب",
        "وارد مجلس شد",
        "بازداشت",
        "هک",
        "حمله",
        "انتقال",
        "جابجایی",
        "فعال شدن",
        "خرید",
        "فروش",
        "سرمایه‌گذاری",
        "سرمایه گذاری",
        "راه‌اندازی",
        "راه اندازی",
        "تغییر",
        "افزایش",
        "کاهش",
        "رسید",
        "بسته شد",
        "شروع شد",
        "توقف",
        "approved",
        "announced",
        "report",
        "warning",
        "hack",
        "attack",
        "launch",
        "bought",
        "sold"
    ];

    public static List<NewsCandidate> Extract(
        string sourceContent,
        string sourceTitle,
        string sourceUrl,
        string sourceEngine,
        int sourceIndex,
        string query,
        DateTimeOffset? now = null,
        IReadOnlyDictionary<string, DateTimeOffset?>? publishedDates = null)
    {
        var candidates = new List<NewsCandidate>();

        if (string.IsNullOrWhiteSpace(sourceContent))
            return candidates;

        now ??= DateTimeOffset.Now;

        var lines = sourceContent
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(NormalizeLine)
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .ToList();

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];

            if (!LooksLikeHeadline(line))
            {
                Console.WriteLine(
                    $"NEWS DEBUG REJECT HEADLINE => {line}");

                continue;
            }

            var timeText = string.Empty;

            if (i + 1 < lines.Count &&
                IsTimeOrDate(lines[i + 1]))
            {
                timeText = lines[i + 1];
            }
            else if (i > 0 &&
                     IsTimeOrDate(lines[i - 1]))
            {
                timeText = lines[i - 1];
            }

            if (IsPromotional(line))
                continue;

            if (IsObviousNonNews(line))
                continue;

            if (!IsRelevantToQuery(line, query))
            {
                Console.WriteLine(
                    $"NEWS DEBUG REJECT RELEVANCE => Headline={line} Query={query}");

                continue;
            }

            var publishedAt =
            ParsePublishedAt(
                timeText,
                now.Value);

        if (publishedAt is null &&
            publishedDates is not null)
        {
            if (publishedDates.TryGetValue(
                    NormalizeMetadataKey(line),
                    out var metadataPublishedAt) &&
                metadataPublishedAt is not null)
            {
                publishedAt = metadataPublishedAt;
            }
            else if (publishedDates.TryGetValue(
                         sourceUrl.Trim(),
                         out var urlPublishedAt) &&
                     urlPublishedAt is not null)
            {
                publishedAt = urlPublishedAt;

                Console.WriteLine(
                    $"NEWS DEBUG DATE FROM URL => Headline={line} PublishedAt={publishedAt:O}");
            }
        }

        // v12 HARD RULE:
            // A news candidate without a parseable publication time/date
            // is not eligible for "latest news" ranking.
            if (publishedAt is null)
            {
                Console.WriteLine(
                    $"NEWS DEBUG REJECT DATE => Headline={line} Time={timeText}");

                continue;
            }

            var recencyScore =
                CalculateRecencyScore(
                    publishedAt.Value,
                    now.Value);

            var score =
                ScoreHeadline(
                    line,
                    sourceUrl);

            candidates.Add(
                new NewsCandidate
                {
                    SourceTitle = sourceTitle ?? string.Empty,
                    SourceUrl = sourceUrl ?? string.Empty,
                    SourceEngine = sourceEngine ?? string.Empty,
                    Headline = line,
                    TimeText = timeText,
                    SourceIndex = sourceIndex,
                    Score = score,
                    PublishedAt = publishedAt,
                    RecencyScore = recencyScore
                });
        }

        return candidates;
    }

    public static List<NewsCandidate> Deduplicate(
        IEnumerable<NewsCandidate> candidates)
    {
        var result = new List<NewsCandidate>();

        foreach (var candidate in candidates
                     .OrderByDescending(x => x.PublishedAt)
                     .ThenByDescending(x => x.Score))
        {
            var duplicate = result.Any(existing =>
                AreSimilar(existing.Headline, candidate.Headline));

            if (!duplicate)
                result.Add(candidate);
        }

        return result;
    }

    private static bool LooksLikeHeadline(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return false;

        if (line.Length < 20 || line.Length > 220)
            return false;

        if (IsTimeOrDate(line))
            return false;

        var normalized =
            NormalizeForComparison(line);

        if (normalized.Contains(
                "بررسی سریع جدیدترین",
                StringComparison.Ordinal) ||
            normalized.Contains(
                "آخرین اخبار",
                StringComparison.Ordinal) ||
            normalized.Contains(
                "جدیدترین اخبار",
                StringComparison.Ordinal) ||
            normalized.Contains(
                "اخبار بیت کوین",
                StringComparison.Ordinal) ||
            normalized.Contains(
                "اخبار ارزهای دیجیتال",
                StringComparison.Ordinal) ||
            normalized.Equals(
                "مشاهده مطلب",
                StringComparison.Ordinal) ||
            normalized.Equals(
                "نمایش بیشتر",
                StringComparison.Ordinal))
        {
            return false;
        }

        if (line.StartsWith(
                "صعودی",
                StringComparison.OrdinalIgnoreCase) ||
            line.StartsWith(
                "نزولی",
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return ContainsLetter(line);
    }

    private static bool IsTimeOrDate(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return false;

        var normalized = NormalizeLine(line);

        if (RelativeTimeRegex.IsMatch(normalized))
            return true;

        if (PersianDateRegex.IsMatch(normalized))
            return true;

        if (GregorianDateRegex.IsMatch(normalized))
            return true;

        return false;
    }

    private static DateTimeOffset? ParsePublishedAt(
        string timeText,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(timeText))
            return null;

        var normalized =
            NormalizeForComparison(timeText);

        var relativeMatch =
            Regex.Match(
                normalized,
                @"^(?:حدود\s*)?(\d+)\s*(دقیقه|ساعت|روز)\s*(?:قبل)?$",
                RegexOptions.IgnoreCase);

        if (relativeMatch.Success &&
            int.TryParse(
                relativeMatch.Groups[1].Value,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var amount))
        {
            var unit = relativeMatch.Groups[2].Value;

            if (unit == "دقیقه")
                return now.AddMinutes(-amount);

            if (unit == "ساعت")
                return now.AddHours(-amount);

            if (unit == "روز")
                return now.AddDays(-amount);
        }

        var persianMatch =
            Regex.Match(
                normalized,
                @"^(?:(?:شنبه|یکشنبه|دوشنبه|سه‌شنبه|چهارشنبه|پنجشنبه|جمعه)\s*)?"
                + @"(فروردین|اردیبهشت|خرداد|تیر|مرداد|شهریور|مهر|آبان|آذر|دی|بهمن|اسفند)"
                + @"\s+(\d{1,2})(?:,\s*|\s+)(\d{4})"
                + @"(?:\s*\|\s*(\d{1,2}):(\d{2}))?$");

        if (persianMatch.Success &&
            int.TryParse(
                persianMatch.Groups[2].Value,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var day) &&
            int.TryParse(
                persianMatch.Groups[3].Value,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var year))
        {
            var month =
                Array.FindIndex(
                    PersianMonths,
                    monthName =>
                        string.Equals(
                            monthName,
                            persianMatch.Groups[1].Value,
                            StringComparison.Ordinal)) + 1;

            if (month >= 1 &&
                day >= 1 &&
                year >= 1)
            {
                try
                {
                    var calendar = new PersianCalendar();

                    var hour =
                        persianMatch.Groups[4].Success
                            ? int.Parse(
                                persianMatch.Groups[4].Value,
                                CultureInfo.InvariantCulture)
                            : 0;

                    var minute =
                        persianMatch.Groups[5].Success
                            ? int.Parse(
                                persianMatch.Groups[5].Value,
                                CultureInfo.InvariantCulture)
                            : 0;

                    var dateTime =
                        calendar.ToDateTime(
                            year,
                            month,
                            day,
                            hour,
                            minute,
                            0,
                            0);

                    return new DateTimeOffset(
                        dateTime,
                        now.Offset);
                }
                catch (ArgumentOutOfRangeException)
                {
                    return null;
                }
            }
        }

        var slashMatch =
            Regex.Match(
                normalized,
                @"^(\d{1,2})[/-](\d{1,2})[/-](\d{4})$");

        if (slashMatch.Success &&
            int.TryParse(
                slashMatch.Groups[1].Value,
                out var a) &&
            int.TryParse(
                slashMatch.Groups[2].Value,
                out var b) &&
            int.TryParse(
                slashMatch.Groups[3].Value,
                out var c))
        {
            // Prefer Gregorian interpretation for YYYY/MM/DD.
            if (slashMatch.Groups[1].Value.Length == 4)
            {
                try
                {
                    return new DateTimeOffset(
                        c,
                        b,
                        a,
                        0,
                        0,
                        0,
                        now.Offset);
                }
                catch
                {
                    return null;
                }
            }

            try
            {
                return new DateTimeOffset(
                    c,
                    b,
                    a,
                    0,
                    0,
                    0,
                    now.Offset);
            }
            catch
            {
                return null;
            }
        }

        var isoMatch =
            Regex.Match(
                normalized,
                @"^(\d{4})[/-](\d{1,2})[/-](\d{1,2})$");

        if (isoMatch.Success &&
            int.TryParse(isoMatch.Groups[1].Value, out var isoYear) &&
            int.TryParse(isoMatch.Groups[2].Value, out var isoMonth) &&
            int.TryParse(isoMatch.Groups[3].Value, out var isoDay))
        {
            try
            {
                return new DateTimeOffset(
                    isoYear,
                    isoMonth,
                    isoDay,
                    0,
                    0,
                    0,
                    now.Offset);
            }
            catch
            {
                return null;
            }
        }

        var englishMatch =
            Regex.Match(
                normalized,
                @"^(jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*\s+(\d{1,2})(?:,\s*|\s+)(\d{4})$",
                RegexOptions.IgnoreCase);

        if (englishMatch.Success &&
            int.TryParse(englishMatch.Groups[2].Value, out var englishDay) &&
            int.TryParse(englishMatch.Groups[3].Value, out var englishYear))
        {
            try
            {
                var monthName =
                    englishMatch.Groups[1].Value[..3];

                var englishMonth =
                    DateTime.ParseExact(
                        monthName,
                        "MMM",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None).Month;

                return new DateTimeOffset(
                    englishYear,
                    englishMonth,
                    englishDay,
                    0,
                    0,
                    0,
                    now.Offset);
            }
            catch
            {
                return null;
            }
        }

        return null;
    }

    private static int CalculateRecencyScore(
        DateTimeOffset publishedAt,
        DateTimeOffset now)
    {
        var age = now - publishedAt;

        if (age < TimeSpan.Zero)
            age = TimeSpan.Zero;

        if (age <= TimeSpan.FromHours(1))
            return 1000;

        if (age <= TimeSpan.FromHours(3))
            return 900;

        if (age <= TimeSpan.FromHours(6))
            return 800;

        if (age <= TimeSpan.FromHours(12))
            return 650;

        if (age <= TimeSpan.FromHours(24))
            return 500;

        if (age <= TimeSpan.FromHours(48))
            return 350;

        if (age <= TimeSpan.FromHours(72))
            return 200;

        if (age <= TimeSpan.FromDays(7))
            return 75;

        return 0;
    }

    private static bool IsPromotional(string headline)
    {
        var normalized = NormalizeForComparison(headline);

        return PromotionalSignals.Any(signal =>
            normalized.Contains(
                NormalizeForComparison(signal),
                StringComparison.Ordinal));
    }

    private static bool IsObviousNonNews(string headline)
    {
        var normalized = NormalizeForComparison(headline);

        var hardNonNewsSignals = new[]
        {
            "تحلیل جامع",
            "بررسی جامع",
            "تحلیل تکنیکال",
            "تحلیل قیمت",
            "قیمت بیت کوین",
            "خرید بیت کوین",
            "فروش بیت کوین",
            "پیش بینی قیمت",
            "پیش‌بینی قیمت",
            "پیش بینی هوش مصنوعی",
            "پیش‌بینی هوش مصنوعی",
            "پیش بینی",
            "پیش‌بینی",
            "آموزش",
            "راهنمای خرید",
            "چگونه بیت کوین بخریم"
        };

        var hasHardNonNewsSignal =
            hardNonNewsSignals.Any(signal =>
                normalized.Contains(
                    NormalizeForComparison(signal),
                    StringComparison.Ordinal));

        if (hasHardNonNewsSignal)
        {
            var hasConcreteNewsSignal =
                NewsSignals.Any(signal =>
                    normalized.Contains(
                        NormalizeForComparison(signal),
                        StringComparison.Ordinal));

            if (!hasConcreteNewsSignal)
                return true;
        }

        var predictionSignals = new[]
        {
            "محتمل است",
            "محتمل هستند",
            "احتمال دارد",
            "احتمالاً",
            "احتمال می‌رود",
            "احتمال می رود",
            "ممکن است",
            "پیش بینی می‌شود",
            "پیش‌بینی می‌شود",
            "پیش بینی میشود",
            "پیش‌بینی میشود",
            "انتظار می‌رود",
            "انتظار می رود",
            "سناریو",
            "سناریوی",
            "هدف قیمتی",
            "مسیر بعدی",
            "در صورت",
            "اگر نرخ",
            "اگر قیمت"
        };

        var hasPredictionSignal =
            predictionSignals.Any(signal =>
                normalized.Contains(
                    NormalizeForComparison(signal),
                    StringComparison.Ordinal));

        if (hasPredictionSignal)
        {
            var strongConcreteEventSignals = new[]
            {
                "هک شد",
                "بازداشت شد",
                "تصویب شد",
                "وارد مجلس شد",
                "اعلام کرد",
                "اعلام شد",
                "منتشر شد",
                "راه اندازی شد",
                "راه‌اندازی شد",
                "فعال شد",
                "جابجا شد",
                "انتقال یافت"
            };

            var hasStrongConcreteEvent =
                strongConcreteEventSignals.Any(signal =>
                    normalized.Contains(
                        NormalizeForComparison(signal),
                        StringComparison.Ordinal));

            if (!hasStrongConcreteEvent)
                return true;
        }

        return false;
    }

    private static bool IsRelevantToQuery(
        string headline,
        string query)
    {
        var normalizedHeadline =
            NormalizeForComparison(headline);

        var normalizedQuery =
            NormalizeForComparison(query);

        if (normalizedQuery.Contains(
                "bitcoin",
                StringComparison.Ordinal) ||
            normalizedQuery.Contains(
                "بیت کوین",
                StringComparison.Ordinal) ||
            normalizedQuery.Contains(
                "btc",
                StringComparison.Ordinal))
        {
            return normalizedHeadline.Contains(
                       "bitcoin",
                       StringComparison.Ordinal) ||
                   normalizedHeadline.Contains(
                       "بیت کوین",
                       StringComparison.Ordinal) ||
                   normalizedHeadline.Contains(
                       "btc",
                       StringComparison.Ordinal);
        }

        var stopWords = new HashSet<string>(
            new[]
            {
                // English news/search instructions
                "latest",
                "news",
                "about",
                "published",
                "publish",
                "on",
                "today",
                "yesterday",
                "recent",
                "recently",
                "newest",
                "breaking",
                "find",
                "give",
                "show",
                "get",
                "only",
                "real",
                "actual",
                "current",
                "latestnews",

                // English date/time words
                "january",
                "february",
                "march",
                "april",
                "may",
                "june",
                "july",
                "august",
                "september",
                "october",
                "november",
                "december",
                "monday",
                "tuesday",
                "wednesday",
                "thursday",
                "friday",
                "saturday",
                "sunday",

                // Persian news/search instructions
                "آخرین",
                "جدیدترین",
                "اخبار",
                "خبر",
                "خبرها",
                "خبرهای",
                "امروز",
                "دیروز",
                "اخیر",
                "جدید",
                "فوری",
                "لحظه‌ای",
                "لحظه",
                "منتشر",
                "منتشرشده",
                "انتشار",
                "تاریخ",
                "پیدا",
                "بیاب",
                "نمایش",
                "فقط",
                "واقعی",
                "جدیدترین‌ها",
                "جدیدترینها",

                // Persian date/time words
                "فروردین",
                "اردیبهشت",
                "خرداد",
                "تیر",
                "مرداد",
                "شهریور",
                "مهر",
                "آبان",
                "آذر",
                "دی",
                "بهمن",
                "اسفند"
            },
            StringComparer.OrdinalIgnoreCase);

        var queryTokens =
            normalizedQuery
                .Split(
                    new[]
                    {
                        ' ',
                        '\t',
                        ',',
                        '.',
                        '،',
                        '؛',
                        ':',
                        ';',
                        '/',
                        '-',
                        '–',
                        '—',
                        '(',
                        ')'
                    },
                    StringSplitOptions.RemoveEmptyEntries)
                .Where(token => token.Length >= 3)
                .Where(token => !stopWords.Contains(token))
                .Where(token => token.Any(char.IsLetter))
                .Where(token => !token.All(char.IsDigit))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

        if (queryTokens.Length == 0)
            return true;

        var matchedTokens =
            queryTokens.Count(
                token => normalizedHeadline.Contains(
                    token,
                    StringComparison.Ordinal));

        return matchedTokens >=
               Math.Max(
                   1,
                   (queryTokens.Length + 1) / 2);
    }

    private static int ScoreHeadline(
        string headline,
        string? sourceUrl)
    {
        var score = 0;

        var normalizedHeadline =
            NormalizeForComparison(headline);

        foreach (var signal in NewsSignals)
        {
            if (normalizedHeadline.Contains(
                    NormalizeForComparison(signal),
                    StringComparison.Ordinal))
            {
                score += 12;
            }
        }

        var strongNewsSignals = new[]
        {
            "خرید",
            "فروش",
            "رسید",
            "وارد شد",
            "فعال شدن",
            "جابجایی",
            "هک",
            "تصمیم",
            "تصویب",
            "مجلس",
            "اعلام کرد",
            "منتشر شد",
            "راه اندازی",
            "راه‌اندازی"
        };

        foreach (var signal in strongNewsSignals)
        {
            if (normalizedHeadline.Contains(
                    NormalizeForComparison(signal),
                    StringComparison.Ordinal))
            {
                score += 35;
            }
        }

        var analysisSignals = new[]
        {
            "تحلیل جامع",
            "بررسی جامع",
            "تحلیل تکنیکال",
            "تحلیل قیمت",
            "پیش بینی",
            "پیش‌بینی",
            "داده‌ها چه می‌گویند",
            "مسیر بعدی"
        };

        foreach (var signal in analysisSignals)
        {
            if (normalizedHeadline.Contains(
                    NormalizeForComparison(signal),
                    StringComparison.Ordinal))
            {
                score -= 100;
            }
        }

        if (!string.IsNullOrWhiteSpace(sourceUrl) &&
            sourceUrl.Contains(
                "/breaking/",
                StringComparison.OrdinalIgnoreCase))
        {
            score += 50;
        }

        if (!string.IsNullOrWhiteSpace(sourceUrl) &&
            sourceUrl.Contains(
                "/news/",
                StringComparison.OrdinalIgnoreCase))
        {
            score += 30;
        }

        if (!string.IsNullOrWhiteSpace(sourceUrl) &&
            sourceUrl.Contains(
                "/category/",
                StringComparison.OrdinalIgnoreCase))
        {
            score -= 10;
        }

        return score;
    }

    private static bool AreSimilar(
        string first,
        string second)
    {
        var firstTokens = Tokenize(first);
        var secondTokens = Tokenize(second);

        if (firstTokens.Count == 0 || secondTokens.Count == 0)
            return false;

        var intersection =
            firstTokens.Intersect(secondTokens).Count();

        var union =
            firstTokens.Union(secondTokens).Count();

        if (union == 0)
            return false;

        var jaccard =
            (double)intersection / union;

        return jaccard >= 0.72;
    }

    private static HashSet<string> Tokenize(string value)
    {
        return NormalizeForComparison(value)
            .Split(
                new[]
                {
                    ' ', '\t', ',', '.', '،', '؛', ':', ';',
                    '-', '–', '—', '!', '?', '؟', '(', ')',
                    '[', ']', '/', '|'
                },
                StringSplitOptions.RemoveEmptyEntries)
            .Where(token => token.Length >= 2)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static string NormalizeMetadataKey(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        return Regex.Replace(
                value,
                @"\s+",
                " ")
            .Trim()
            .ToLowerInvariant();
    }

    private static string NormalizeLine(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var normalized =
            value
                .Replace('\u00A0', ' ')
                .Replace('\u200C', '‌')
                .Trim();

        normalized =
            Regex.Replace(
                normalized,
                @"[ \t]+",
                " ");

        return normalized;
    }

    private static string NormalizeForComparison(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var normalized =
            NormalizeLine(value)
                .Replace('ي', 'ی')
                .Replace('ى', 'ی')
                .Replace('ك', 'ک')
                .Replace('ۀ', 'ه')
                .Replace('ة', 'ه')
                .Replace('ؤ', 'و')
                .Replace('إ', 'ا')
                .Replace('أ', 'ا')
                .Replace('ٱ', 'ا');

        var builder = new StringBuilder(normalized.Length);

        foreach (var character in normalized)
        {
            builder.Append(
                character switch
                {
                    '۰' => '0',
                    '۱' => '1',
                    '۲' => '2',
                    '۳' => '3',
                    '۴' => '4',
                    '۵' => '5',
                    '۶' => '6',
                    '۷' => '7',
                    '۸' => '8',
                    '۹' => '9',

                    '٠' => '0',
                    '١' => '1',
                    '٢' => '2',
                    '٣' => '3',
                    '٤' => '4',
                    '٥' => '5',
                    '٦' => '6',
                    '٧' => '7',
                    '٨' => '8',
                    '٩' => '9',

                    _ => character
                });
        }

        return builder
            .ToString()
            .ToLowerInvariant();
    }

    private static bool ContainsLetter(string value)
    {
        foreach (var character in value)
        {
            if (char.IsLetter(character))
                return true;
        }

        return false;
    }
}
