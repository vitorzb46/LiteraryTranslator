using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

public sealed record ExportResult(bool Success, string? Error)
{
    public static ExportResult Ok() => new(true, null);

    public static ExportResult Fail(string error) => new(false, error);
}

/// <summary>
/// S2-18/22: exports a chapter as plain text after validating the inline tags (S2-19..21) and
/// stripping them together with the escaping.
/// </summary>
public static class TxtExporter
{
    public static ExportResult Export(IReadOnlyList<Segment> segments, string path)
    {
        var invalid = segments
            .Where(segment => !InlineTags.IsValid(segment.EffectiveText))
            .Select(segment => segment.Ordinal + 1)
            .ToList();

        if (invalid.Count > 0)
        {
            return ExportResult.Fail($"Tags não pareadas ou cruzadas nos segmentos: {string.Join(", ", invalid)}.");
        }

        try
        {
            var text = string.Join("\n\n", segments.Select(segment => InlineTags.Strip(segment.EffectiveText)));
            File.WriteAllText(path, text);
            return ExportResult.Ok();
        }
        catch (Exception exception)
        {
            return ExportResult.Fail($"Não foi possível exportar: {exception.Message}");
        }
    }
}
