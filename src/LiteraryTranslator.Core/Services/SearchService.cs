using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

public sealed record SearchHit(
    long SegmentId,
    int Ordinal,
    string Field,
    string Context,
    int ContextMatchIndex,
    int MatchLength,
    int MatchIndex);

/// <summary>
/// S7-1..4: case-insensitive substring search over the chapter's original and translated text,
/// with 60 characters of context on each side and document order.
/// </summary>
public static class SearchService
{
    public const int ContextLength = 60;
    public const string Original = "original";
    public const string Translated = "traduzido";

    public static IReadOnlyList<SearchHit> Search(IReadOnlyList<Segment> segments, string? term)
    {
        var needle = (term ?? string.Empty).Trim();
        if (needle.Length == 0)
        {
            return [];
        }

        var hits = new List<SearchHit>();
        foreach (var segment in segments.OrderBy(segment => segment.Ordinal))
        {
            AddHits(hits, segment, segment.Source, Original, needle);
            AddHits(hits, segment, segment.Target, Translated, needle);
        }

        return hits;
    }

    private static void AddHits(
        List<SearchHit> hits,
        Segment segment,
        string text,
        string field,
        string needle)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var index = 0;
        while (index <= text.Length - needle.Length)
        {
            index = text.IndexOf(needle, index, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                return;
            }

            var start = Math.Max(0, index - ContextLength);
            var end = Math.Min(text.Length, index + needle.Length + ContextLength);
            var context = text[start..end];
            if (start > 0)
            {
                context = "…" + context;
            }

            if (end < text.Length)
            {
                context += "…";
            }

            var matchIndex = (start > 0 ? 1 : 0) + (index - start);
            hits.Add(new SearchHit(segment.Id, segment.Ordinal, field, context, matchIndex, needle.Length, index));
            index += needle.Length;
        }
    }
}
