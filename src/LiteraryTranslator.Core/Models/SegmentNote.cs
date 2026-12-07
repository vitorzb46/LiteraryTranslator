namespace LiteraryTranslator.Core.Models;

/// <summary>S7-9..11: one note attached to a segment, with author, timestamp and resolved state.</summary>
public sealed class SegmentNote
{
    public long Id { get; set; }
    public long SegmentId { get; set; }
    public string Text { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    public bool Resolved { get; set; }
}
