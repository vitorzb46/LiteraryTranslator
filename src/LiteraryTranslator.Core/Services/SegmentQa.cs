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
    private static readonly string[] PairedTags = { "b", "i", "u" };

    [GeneratedRegex(@"\d+(?:[.,:]\d+)*")]
    private static partial Regex NumberPattern();

    public static IReadOnlyList<QaIssue> Check(Segment segment, IReadOnlyList<GlossaryEntry> glossary)
    {
        var issues = new List<QaIssue>();
        var target = segment.Target ?? string.Empty;

        if (string.IsNullOrWhiteSpace(target))
        {
            issues.Add(new QaIssue(QaCategory.EmptyTarget, "Segmento sem tradução", true));
            return issues;
        }

        var sourceNumbers = NumberPattern().Matches(segment.Source).Select(m => m.Value).ToHashSet(StringComparer.Ordinal);
        var targetNumbers = NumberPattern().Matches(target).Select(m => m.Value).ToHashSet(StringComparer.Ordinal);
        foreach (var number in sourceNumbers)
        {
            if (!targetNumbers.Contains(number))
            {
                issues.Add(new QaIssue(QaCategory.Numbers, $"Número ausente no destino: {number}", false));
            }
        }

        foreach (var tag in PairedTags)
        {
            var open = Regex.Matches(target, $"<{tag}>", RegexOptions.IgnoreCase).Count;
            var close = Regex.Matches(target, $"</{tag}>", RegexOptions.IgnoreCase).Count;
            if (open != close)
            {
                issues.Add(new QaIssue(QaCategory.Tags, $"Tags <{tag}> não pareadas", true));
            }
        }

        if (target.Contains("  ", StringComparison.Ordinal))
        {
            issues.Add(new QaIssue(QaCategory.Punctuation, "Espaçamento duplicado", false));
        }

        if (target.Trim().Length != target.TrimEnd().Length)
        {
            issues.Add(new QaIssue(QaCategory.Punctuation, "Espaço no fim do segmento", false));
        }

        var sourceText = segment.Source ?? string.Empty;
        var sourceEnds = SentenceEndings.Any(mark => sourceText.TrimEnd().EndsWith(mark, StringComparison.Ordinal));
        var targetEnds = SentenceEndings.Any(mark => target.TrimEnd().EndsWith(mark, StringComparison.Ordinal));
        if (sourceEnds && !targetEnds)
        {
            issues.Add(new QaIssue(QaCategory.Punctuation, "Pontuação final ausente", false));
        }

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
}
