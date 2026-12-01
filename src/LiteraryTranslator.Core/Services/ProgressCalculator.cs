using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

public static class ProgressCalculator
{
    /// <summary>Percent of segments that carry a finished translation, floored.</summary>
    public static int PercentTranslated(IReadOnlyCollection<Segment> segments)
    {
        if (segments.Count == 0)
        {
            return 0;
        }

        var done = segments.Count(segment =>
            segment.Status is SegmentStatus.Translated or SegmentStatus.Approved);

        return (int)Math.Floor(done * 100.0 / segments.Count);
    }
}
