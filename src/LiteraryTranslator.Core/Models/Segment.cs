namespace LiteraryTranslator.Core.Models;

public sealed class Segment
{
    public long Id { get; set; }
    public long ChapterId { get; set; }
    public int Ordinal { get; set; }

    /// <summary>Paragraph the segment came from, so the context view can show whole paragraphs.</summary>
    public int Paragraph { get; set; }
    public string Source { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public SegmentStatus Status { get; set; } = SegmentStatus.Empty;
    public DateTimeOffset? UpdatedAt { get; set; }

    /// <summary>Untranslated segments export the original (S2-24: import→export without editing).</summary>
    public string EffectiveText => string.IsNullOrEmpty(Target) ? Source : Target;
}
