using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

public static class SegmentEditing
{
    /// <summary>
    /// Criterion 37/38: typing into an empty segment makes it a draft; clearing it makes it empty again.
    /// Editing a finished translation returns it to draft, so an old "translated" status never
    /// survives a text change. Other explicit statuses (review/approved) are preserved.
    /// </summary>
    public static SegmentStatus StatusForText(string? text, SegmentStatus current)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return SegmentStatus.Empty;
        }

        return current switch
        {
            SegmentStatus.Empty => SegmentStatus.Draft,
            SegmentStatus.Translated => SegmentStatus.Draft,
            _ => current
        };
    }
}
