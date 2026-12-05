using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

/// <summary>
/// S2-18/23: exports a chapter as .docx, one paragraph per segment, applying the inline tags as
/// bold/italic/underline runs and unescaping literal angle brackets.
/// </summary>
public static class DocxExporter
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
            using var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
            var main = document.AddMainDocumentPart();
            main.Document = new Document(new Body());
            var body = main.Document.Body!;

            foreach (var segment in segments)
            {
                var paragraph = new Paragraph();
                foreach (var run in InlineTags.ToRuns(segment.EffectiveText))
                {
                    var properties = new RunProperties();
                    if (run.Bold)
                    {
                        properties.Append(new Bold());
                    }

                    if (run.Italic)
                    {
                        properties.Append(new Italic());
                    }

                    if (run.Underline)
                    {
                        properties.Append(new Underline { Val = UnderlineValues.Single });
                    }

                    var element = new Run();
                    if (properties.HasChildren)
                    {
                        element.Append(properties);
                    }

                    element.Append(new Text(InlineTags.Unescape(run.Text)) { Space = SpaceProcessingModeValues.Preserve });
                    paragraph.Append(element);
                }

                body.Append(paragraph);
            }

            main.Document.Save();
            return ExportResult.Ok();
        }
        catch (Exception exception)
        {
            return ExportResult.Fail($"Não foi possível exportar o .docx: {exception.Message}");
        }
    }
}
