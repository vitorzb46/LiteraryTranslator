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
    Terminology
}

public sealed record QaIssue(QaCategory Category, string Message, bool IsBlocking);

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

    [GeneratedRegex(@"[,;:!?](?!\s|$)")]
    private static partial Regex MissingSpaceAfterPunctuationPattern();

    [GeneratedRegex(@"(?<!\d)\.(?!\s|$|\d)")]
    private static partial Regex MissingSpaceAfterDotPattern();

    public static IReadOnlyList<QaIssue> Check(Segment segment, IReadOnlyList<GlossaryEntry> glossary)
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
                issues.Add(new QaIssue(QaCategory.Numbers, $"Data ausente ou incorreta no destino: {date}", false));
        }

        // S6-5 & S6-6: Crossed or unpaired tags
        if (HasUnpairedTags(target, out var unpairedTag))
            issues.Add(new QaIssue(QaCategory.Tags, $"Tags <{unpairedTag}> não pareadas ou cruzadas", true));

        // S6-8: Punctuation and spacing checks
        if (DoubleSpacePattern().IsMatch(target))
            issues.Add(new QaIssue(QaCategory.Punctuation, "Espaçamento duplicado", false));

        if (SpaceBeforePunctuationPattern().IsMatch(target))
            issues.Add(new QaIssue(QaCategory.Punctuation, "Espaço antes de pontuação", false));

        if (MissingSpaceAfterPunctuationPattern().IsMatch(target) || MissingSpaceAfterDotPattern().IsMatch(target))
            issues.Add(new QaIssue(QaCategory.Punctuation, "Falta de espaço após pontuação", false));

        var sourceEnds = SentenceEndings.Any(mark => sourceText.TrimEnd().EndsWith(mark, StringComparison.Ordinal));
        var targetEnds = SentenceEndings.Any(mark => target.TrimEnd().EndsWith(mark, StringComparison.Ordinal));
        if (sourceEnds && !targetEnds)
            issues.Add(new QaIssue(QaCategory.Punctuation, "Pontuação final ausente", false));

        // S6-2: Terminology
        foreach (var match in GlossaryMatcher.Find(glossary, sourceText))
        {
            var expected = TextSimilarity.Normalize(match.Entry.Target);
            if (expected.Length > 0 && !TextSimilarity.Normalize(target).Contains(expected, StringComparison.Ordinal))
            {
                issues.Add(new QaIssue(
                    QaCategory.Terminology,
                    $"Termo do glossário não usado: “{match.Entry.Source}” → “{match.Entry.Target}”",
                    false));
            }
        }

        return issues;
    }

    private static string NormalizeNumber(string num)
    {
        // Removes thousand separators but keeps decimal separators (1.000 -> 1000, 1.00 -> 1.00)
        return Regex.Replace(num, @"(?<=\d)[.,](?=\d{3}\b)", "");
    }

    private static HashSet<string> ExtractDates(string text)
    {
        var dates = new HashSet<string>();
        var formats = new[] { "dd/MM/yyyy", "dd-MM-yyyy", "dd.MM.yyyy", "MM/dd/yyyy", "MM-dd-yyyy", "yyyy-MM-dd" };
        
        foreach (Match match in DatePattern().Matches(text))
        {
            foreach (var format in formats)
            {
                if (DateTime.TryParseExact(match.Value, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                    dates.Add(dt.ToString("yyyy-MM-dd"));
            }
        }
        return dates;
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