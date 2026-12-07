using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

public sealed record ChapterStatistics(
    int TotalSegments,
    int TranslatedSegments,
    int PercentTranslated,
    int SourceWords,
    int SourceCharacters,
    int TargetWords,
    int TargetCharacters);

/// <summary>
/// S7-12/13: per-chapter word/character counts (tags and escapes removed) and the floored
/// "translated + approved" percentage.
/// </summary>
public static class StatisticsService
{
    public static ChapterStatistics Calculate(IReadOnlyList<Segment> segments)
    {
        var total = segments.Count;
        var translated = segments.Count(segment =>
            segment.Status is SegmentStatus.Translated or SegmentStatus.Approved);
        var percent = total == 0 ? 0 : (int)Math.Floor(translated * 100.0 / total);

        return new ChapterStatistics(
            total,
            translated,
            percent,
            segments.Sum(segment => WordCount(segment.Source)),
            segments.Sum(segment => InlineTags.Strip(segment.Source).Length),
            segments.Sum(segment => WordCount(segment.Target)),
            segments.Sum(segment => InlineTags.Strip(segment.Target).Length));
    }

    private static int WordCount(string? text)
        => InlineTags.Strip(text).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
}
