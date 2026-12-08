using System.Text;
using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

public sealed record SearchHit(
    long SegmentId,
    int Ordinal,
    string Field,
    string Context,
    int ContextMatchIndex,
    int MatchLength,
    int MatchIndex,
    int Occurrence);

/// <summary>
/// S7-1..4: case-insensitive substring search over the chapter's original and translated text,
/// with 60 characters of context on each side and document order. Matching runs on the rendered
/// text (inline tags and entities decoded); the hit keeps the raw offsets so selection/replace
/// still target the stored string.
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

        var (rendered, map, mapEnd) = StripWithMap(text);
        var occurrence = 0;
        var index = 0;
        while (index <= rendered.Length - needle.Length)
        {
            index = rendered.IndexOf(needle, index, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                return;
            }

            var last = index + needle.Length - 1;
            var rawStart = map[index];
            var rawEnd = mapEnd[last];
            if (!IsContiguous(map, mapEnd, index, needle.Length))
            {
                // The match spans an inline tag (<b>foo</b>bar); do not offer a raw range.
                index += needle.Length;
                continue;
            }

            occurrence++;
            var start = Math.Max(0, rawStart - ContextLength);
            var end = Math.Min(text.Length, rawEnd + ContextLength);
            var context = text[start..end];
            if (start > 0)
            {
                context = "…" + context;
            }

            if (end < text.Length)
            {
                context += "…";
            }

            var matchIndex = (start > 0 ? 1 : 0) + (rawStart - start);
            hits.Add(new SearchHit(
                segment.Id,
                segment.Ordinal,
                field,
                context,
                matchIndex,
                rawEnd - rawStart,
                rawStart,
                occurrence));
            index += needle.Length;
        }
    }

    private static bool IsContiguous(int[] map, int[] mapEnd, int index, int length)
    {
        for (var offset = 0; offset < length - 1; offset++)
        {
            if (mapEnd[index + offset] != map[index + offset + 1])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Decodes tags/entities and records each rendered character's raw start/end.</summary>
    private static (string Text, int[] Map, int[] MapEnd) StripWithMap(string text)
    {
        var builder = new StringBuilder(text.Length);
        var map = new List<int>(text.Length);
        var mapEnd = new List<int>(text.Length);
        var index = 0;
        while (index < text.Length)
        {
            if (text[index] == '<' && TryTagEnd(text, index, out var tagEnd))
            {
                index = tagEnd;
                continue;
            }

            if (text[index] == '&' && index + 4 <= text.Length)
            {
                if (text.AsSpan(index, 4).SequenceEqual("&lt;"))
                {
                    builder.Append('<');
                    map.Add(index);
                    mapEnd.Add(index + 4);
                    index += 4;
                    continue;
                }

                if (text.AsSpan(index, 4).SequenceEqual("&gt;"))
                {
                    builder.Append('>');
                    map.Add(index);
                    mapEnd.Add(index + 4);
                    index += 4;
                    continue;
                }

                if (index + 5 <= text.Length && text.AsSpan(index, 5).SequenceEqual("&amp;"))
                {
                    builder.Append('&');
                    map.Add(index);
                    mapEnd.Add(index + 5);
                    index += 5;
                    continue;
                }
            }

            builder.Append(text[index]);
            map.Add(index);
            mapEnd.Add(index + 1);
            index++;
        }

        return (builder.ToString(), map.ToArray(), mapEnd.ToArray());
    }

    private static bool TryTagEnd(string text, int start, out int end)
    {
        var close = text.IndexOf('>', start + 1);
        if (close < 0)
        {
            end = start;
            return false;
        }

        var name = text.AsSpan(start + 1, close - start - 1);
        if (name.SequenceEqual("b") || name.SequenceEqual("/b") ||
            name.SequenceEqual("i") || name.SequenceEqual("/i") ||
            name.SequenceEqual("u") || name.SequenceEqual("/u"))
        {
            end = close + 1;
            return true;
        }

        end = start;
        return false;
    }
}
