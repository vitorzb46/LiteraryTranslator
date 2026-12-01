using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

public static class SegmentEditing
{
    /// <summary>
    /// Criterion 37/38: typing into an empty segment makes it a draft; clearing it makes it empty again.
    /// Any explicit status the translator set is preserved while text remains.
    /// </summary>
    public static SegmentStatus StatusForText(string? text, SegmentStatus current)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return SegmentStatus.Empty;
        }

        return current == SegmentStatus.Empty ? SegmentStatus.Draft : current;
    }
}
