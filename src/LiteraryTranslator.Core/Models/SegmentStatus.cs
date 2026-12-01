namespace LiteraryTranslator.Core.Models;

public enum SegmentStatus
{
    Empty = 0,
    Draft = 1,
    Translated = 2,
    NeedsReview = 3,
    Approved = 4
}

public static class SegmentStatusExtensions
{
    public static string ToStorage(this SegmentStatus status) => status switch
    {
        SegmentStatus.Draft => "draft",
        SegmentStatus.Translated => "translated",
        SegmentStatus.NeedsReview => "needs_review",
        SegmentStatus.Approved => "approved",
        _ => "empty"
    };

    public static SegmentStatus FromStorage(string? value) => value switch
    {
        "draft" => SegmentStatus.Draft,
        "translated" => SegmentStatus.Translated,
        "needs_review" => SegmentStatus.NeedsReview,
        "approved" => SegmentStatus.Approved,
        _ => SegmentStatus.Empty
    };
}
