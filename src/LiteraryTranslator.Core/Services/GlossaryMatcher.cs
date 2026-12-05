using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

public sealed record GlossaryMatch(GlossaryEntry Entry, double Score);

/// <summary>
/// Matches dictionary terms against a segment source (criteria 3/4): a term found verbatim wins,
/// otherwise the best Jaro-Winkler window is used, with a stricter threshold for very short terms.
/// </summary>
public static class GlossaryMatcher
{
    public const double Threshold = 0.85;
    public const double ShortTermThreshold = 0.90;

    public static IReadOnlyList<GlossaryMatch> Find(
        IReadOnlyList<GlossaryEntry> entries,
        string? sourceText,
        double threshold = Threshold)
    {
        if (entries.Count == 0)
        {
            return Array.Empty<GlossaryMatch>();
        }

        var normalizedSource = TextSimilarity.Normalize(sourceText);
        if (normalizedSource.Length == 0)
        {
            return Array.Empty<GlossaryMatch>();
        }

        var tokens = normalizedSource.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var paddedSource = " " + normalizedSource + " ";
        var results = new List<GlossaryMatch>();

        foreach (var entry in entries)
        {
            var term = TextSimilarity.Normalize(entry.Source);
            if (term.Length == 0)
            {
                continue;
            }

            // Whole-word match only: "the" must not match "there".
            if (paddedSource.Contains(" " + term + " ", StringComparison.Ordinal))
            {
                results.Add(new GlossaryMatch(entry, 1.0));
                continue;
            }

            var window = term.Count(c => c == ' ') + 1;
            var best = 0.0;
            var bestRequired = threshold;
            for (var i = 0; i + window <= tokens.Length; i++)
            {
                var candidate = string.Join(' ', tokens.Skip(i).Take(window));
                var score = TextSimilarity.JaroWinkler(term, candidate);
                if (score > best)
                {
                    best = score;
                    // Criterion 4: the term OR the compared span shorter than 4 chars is stricter.
                    bestRequired = Math.Min(term.Length, candidate.Length) <= 3 ? ShortTermThreshold : threshold;
                }
            }

            if (best >= bestRequired)
            {
                results.Add(new GlossaryMatch(entry, best));
            }
        }

        return results.OrderByDescending(match => match.Score).ToList();
    }
}
