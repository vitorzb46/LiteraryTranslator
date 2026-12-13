using System.Globalization;
using System.Text.RegularExpressions;
using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

public enum QaCategory
{
    EmptyTarget,
    Numbers,
    Tags,
    Punctuation,
    Terminology,
    Date
}

public sealed record QaIssue(QaCategory Category, string Message, bool IsBlocking);

public sealed record ChapterQaFinding(int SegmentNumber, Segment Segment, QaIssue Issue);

public sealed record ChapterQaGroup(QaCategory Category, IReadOnlyList<ChapterQaFinding> Findings);

/// <summary>
/// Fast, deterministic checks that can run on every segment without a round trip.
/// Full chapter QA (S6) groups these per category across the chapter.
/// </summary>
public static partial class SegmentQa
{
    private static readonly string[] SentenceEndings = { ".", "!", "?", "…", "\"", "”", "»" };

    [GeneratedRegex(@"\d+(?:[.,:]\d+)*")]
    private static partial Regex NumberPattern();

    [GeneratedRegex(@"\b\d{1,4}[/\-.]\d{1,2}[/\-.]\d{1,4}\b")]
    private static partial Regex DatePattern();

    [GeneratedRegex(@"<(/?)(b|i|u)>", RegexOptions.IgnoreCase)]
    private static partial Regex TagPattern();

    [GeneratedRegex(@"  +")]
    private static partial Regex DoubleSpacePattern();

    [GeneratedRegex(@"\s+[.,;:!?]")]
    private static partial Regex SpaceBeforePunctuationPattern();

    // A comma/colon followed by a digit is a thousands separator or a time (1,000 / 10:30).
    // Closing punctuation is legitimate after a mark: "Não vou.", ..., ?!.
    [GeneratedRegex(@"[,;:](?!\s|$|\d|[!?.…""'”’»)\]—–])")]
    private static partial Regex MissingSpaceAfterPunctuationPattern();

    [GeneratedRegex(@"[!?](?!\s|$|[!?.…""'”’»)\]—–])")]
    private static partial Regex MissingSpaceAfterExclamationPattern();

    [GeneratedRegex(@"(?<!\d)\.(?!\s|$|\d|[!?.…""'”’»)\]—–])")]
    private static partial Regex MissingSpaceAfterDotPattern();

    public static IReadOnlyList<QaIssue> Check(
        Segment segment,
        IReadOnlyList<GlossaryEntry> glossary,
        double glossaryThreshold = GlossaryMatcher.Threshold,
        IReadOnlyList<GlossaryMatch>? glossaryMatches = null)
    {
        var issues = new List<QaIssue>();
        var target = segment.Target ?? string.Empty;

        if (string.IsNullOrWhiteSpace(target))
        {
            issues.Add(new QaIssue(QaCategory.EmptyTarget, "Segmento sem tradução", true));
            return issues;
        }

        if (segment.Status == SegmentStatus.Draft)
            issues.Add(new QaIssue(QaCategory.EmptyTarget, "Segmento não finalizado (rascunho)", true));

        var sourceText = segment.Source ?? string.Empty;

        // S6-3: Numbers with separator normalization (e.g., 1.000 == 1000)
        var sourceNumbers = NumberPattern().Matches(sourceText).Select(m => NormalizeNumber(m.Value)).ToHashSet(StringComparer.Ordinal);
        var targetNumbers = NumberPattern().Matches(target).Select(m => NormalizeNumber(m.Value)).ToHashSet(StringComparer.Ordinal);
        foreach (var number in sourceNumbers)
        {
            if (!targetNumbers.Contains(number))
                issues.Add(new QaIssue(QaCategory.Numbers, $"Número ausente ou incorreto no destino: {number}", false));
        }

        // S6-4: Dates with format normalization (dd/MM/yyyy, MM/dd/yyyy, yyyy-MM-dd)
        var sourceDates = ExtractDates(sourceText);
        var targetDates = ExtractDates(target);
        foreach (var date in sourceDates)
        {
            if (!targetDates.Contains(date))
                issues.Add(new QaIssue(QaCategory.Date, $"Data ausente ou incorreta no destino: {date}", false));
        }

        // S6-5 & S6-6: Crossed or unpaired tags
        if (HasUnpairedTags(target, out var unpairedTag))
            issues.Add(new QaIssue(QaCategory.Tags, $"Tags <{unpairedTag}> não pareadas ou cruzadas", true));

        // S6-8: Punctuation and spacing checks on the rendered text. Inline tags sit between the
        // punctuation and the surrounding text, so a raw check would report a missing space after
        // the final period ("material.</i>") and a missing final punctuation (the ">").
        var targetPlain = InlineTags.Strip(target);
        if (DoubleSpacePattern().IsMatch(targetPlain))
            issues.Add(new QaIssue(QaCategory.Punctuation, "Espaçamento duplicado", false));

        if (SpaceBeforePunctuationPattern().IsMatch(targetPlain))
            issues.Add(new QaIssue(QaCategory.Punctuation, "Espaço antes de pontuação", false));

        if (MissingSpaceAfterPunctuationPattern().IsMatch(targetPlain) ||
            MissingSpaceAfterExclamationPattern().IsMatch(targetPlain) ||
            MissingSpaceAfterDotPattern().IsMatch(targetPlain))
            issues.Add(new QaIssue(QaCategory.Punctuation, "Falta de espaço após pontuação", false));

        var sourceEnds = SentenceEndings.Any(mark => sourceText.TrimEnd().EndsWith(mark, StringComparison.Ordinal));
        var targetEnds = SentenceEndings.Any(mark => targetPlain.TrimEnd().EndsWith(mark, StringComparison.Ordinal));
        if (sourceEnds && !targetEnds)
            issues.Add(new QaIssue(QaCategory.Punctuation, "Pontuação final ausente", false));

        // S6-2: Terminology, whole word only ("mar" must not match "maravilha").
        var paddedTarget = " " + TextSimilarity.Normalize(target) + " ";
        foreach (var match in glossaryMatches ?? GlossaryMatcher.Find(glossary, sourceText, glossaryThreshold))
        {
            var expected = TextSimilarity.Normalize(match.Entry.Target);
            if (expected.Length > 0 && !paddedTarget.Contains(" " + expected + " ", StringComparison.Ordinal))
            {
                issues.Add(new QaIssue(
                    QaCategory.Terminology,
                    $"Termo do glossário não usado: “{match.Entry.Source}” → “{match.Entry.Target}”",
                    false));
            }
        }

        return issues;
    }

    /// <summary>
    /// S6-1: runs the per-segment checks across the whole chapter and groups the results by category.
    /// </summary>
    public static IReadOnlyList<ChapterQaGroup> CheckChapter(
        IReadOnlyList<Segment> segments,
        IReadOnlyList<GlossaryEntry> glossary,
        double glossaryThreshold = GlossaryMatcher.Threshold)
    {
        var findings = new List<ChapterQaFinding>();
        for (var index = 0; index < segments.Count; index++)
        {
            foreach (var issue in Check(segments[index], glossary, glossaryThreshold))
            {
                findings.Add(new ChapterQaFinding(index + 1, segments[index], issue));
            }
        }

        return findings
            .GroupBy(finding => finding.Issue.Category)
            .Select(group => new ChapterQaGroup(group.Key, group.ToList()))
            .OrderBy(group => group.Category)
            .ToList();
    }

    private static string NormalizeNumber(string num)
    {
        // Removes thousand separators but keeps decimal separators (1.000 -> 1000, 1.00 -> 1.00)
        return Regex.Replace(num, @"(?<=\d)[.,](?=\d{3}\b)", "");
    }

    private static HashSet<string> ExtractDates(string text)
    {
        var dates = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match match in DatePattern().Matches(text))
        {
            var normalized = NormalizeDate(match.Value);
            if (normalized is not null)
            {
                dates.Add(normalized);
            }
        }

        return dates;
    }

    /// <summary>
    /// One deterministic reading per date, so "01/02/2024" and "02/01/2024" are different dates
    /// instead of both mapping to the same pair (criterion 4). Default order is dd/MM; a component
    /// greater than 12 disambiguates, and a four-digit first component is ISO.
    /// </summary>
    private static string? NormalizeDate(string value)
    {
        var parts = value.Split('/', '-', '.');
        if (parts.Length != 3 ||
            !int.TryParse(parts[0], out var first) ||
            !int.TryParse(parts[1], out var second) ||
            !int.TryParse(parts[2], out var third))
        {
            return null;
        }

        int year;
        int month;
        int day;

        if (parts[0].Length == 4)
        {
            year = first;
            month = second;
            day = third;
        }
        else
        {
            year = parts[2].Length == 2 ? 2000 + third : third;
            if (first > 12)
            {
                day = first;
                month = second;
            }
            else if (second > 12)
            {
                day = second;
                month = first;
            }
            else
            {
                // dd/MM is the product default (pt-BR target).
                day = first;
                month = second;
            }
        }

        if (month is < 1 or > 12 || day is < 1 or > 31 || year is < 1 or > 9999)
        {
            return null;
        }

        try
        {
            return new DateTime(year, month, day).ToString("yyyy-MM-dd");
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static bool HasUnpairedTags(string target, out string? unpairedTag)
    {
        var stack = new Stack<string>();
        var matches = TagPattern().Matches(target);

        foreach (Match match in matches)
        {
            var isClosing = match.Groups[1].Value == "/";
            var tag = match.Groups[2].Value.ToLowerInvariant();

            if (!isClosing)
            {
                stack.Push(tag);
            }
            else
            {
                // If closing tag doesn't match the top of the stack, it's either unpaired or crossed
                if (stack.Count == 0 || stack.Peek() != tag)
                {
                    unpairedTag = tag;
                    return true;
                }
                stack.Pop();
            }
        }

        if (stack.Count > 0)
        {
            unpairedTag = stack.Peek();
            return true;
        }

        unpairedTag = null;
        return false;
    }
}