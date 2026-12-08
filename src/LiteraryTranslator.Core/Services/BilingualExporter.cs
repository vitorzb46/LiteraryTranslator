using System.Net;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

public enum BilingualLayout
{
    SideBySide,
    Interleaved
}

/// <summary>
/// S7-14..19: bilingual HTML/DOCX export, side by side or interleaved, converting the AD-001
/// inline tags to bold/italic/underline and blocking unpaired tags.
/// </summary>
public static class BilingualExporter
{
    public static ExportResult ExportHtml(
        IReadOnlyList<Segment> segments,
        string path,
        BilingualLayout layout)
    {
        var invalid = InvalidSegments(segments);
        if (invalid.Count > 0)
        {
            return ExportResult.Fail(InvalidMessage(invalid));
        }

        try
        {
            File.WriteAllText(path, BuildHtml(segments, layout), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            return ExportResult.Ok();
        }
        catch (Exception exception)
        {
            return ExportResult.Fail($"Não foi possível exportar o .html: {exception.Message}");
        }
    }

    public static ExportResult ExportDocx(
        IReadOnlyList<Segment> segments,
        string path,
        BilingualLayout layout)
    {
        var invalid = InvalidSegments(segments);
        if (invalid.Count > 0)
        {
            return ExportResult.Fail(InvalidMessage(invalid));
        }

        try
        {
            using var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
            var main = document.AddMainDocumentPart();
            main.Document = new Document(new Body());
            var body = main.Document.Body!;

            if (layout == BilingualLayout.SideBySide)
            {
                body.Append(BuildTable(segments));
            }
            else
            {
                foreach (var segment in segments)
                {
                    AppendLabeledParagraph(body, "Original", segment.Source);
                    AppendLabeledParagraph(body, "Tradução", segment.EffectiveText);
                }
            }

            main.Document.Save();
            return ExportResult.Ok();
        }
        catch (Exception exception)
        {
            return ExportResult.Fail($"Não foi possível exportar o .docx: {exception.Message}");
        }
    }

    private static List<int> InvalidSegments(IReadOnlyList<Segment> segments)
        => segments
            .Where(segment => !InlineTags.IsValid(segment.Source) || !InlineTags.IsValid(segment.Target))
            .Select(segment => segment.Ordinal + 1)
            .ToList();

    private static string InvalidMessage(List<int> invalid)
        => $"Tags não pareadas ou cruzadas nos segmentos: {string.Join(", ", invalid)}.";

    private static string BuildHtml(IReadOnlyList<Segment> segments, BilingualLayout layout)
    {
        var builder = new StringBuilder();
        builder.AppendLine("<!DOCTYPE html>");
        builder.AppendLine("<html lang=\"pt-BR\">");
        builder.AppendLine("<head><meta charset=\"utf-8\"><title>Exportação bilíngue</title>");
        builder.AppendLine("<style>body{font-family:Georgia,serif;line-height:1.5}table{border-collapse:collapse;width:100%}th,td{border:1px solid #999;padding:6px;vertical-align:top;text-align:left}.pair{margin-bottom:12px}.label{font-weight:bold}</style>");
        builder.AppendLine("</head><body>");

        if (layout == BilingualLayout.SideBySide)
        {
            builder.AppendLine("<table><thead><tr><th>Original</th><th>Tradução</th></tr></thead><tbody>");
            foreach (var segment in segments)
            {
                builder.Append("<tr><td>")
                    .Append(FormatHtml(segment.Source))
                    .Append("</td><td>")
                    .Append(FormatHtml(segment.EffectiveText))
                    .AppendLine("</td></tr>");
            }

            builder.AppendLine("</tbody></table>");
        }
        else
        {
            foreach (var segment in segments)
            {
                builder.Append("<div class=\"pair\"><p><span class=\"label\">Original:</span> ")
                    .Append(FormatHtml(segment.Source))
                    .AppendLine("</p>");
                builder.Append("<p><span class=\"label\">Tradução:</span> ")
                    .Append(FormatHtml(segment.EffectiveText))
                    .AppendLine("</p></div>");
            }
        }

        builder.AppendLine("</body></html>");
        return builder.ToString();
    }

    private static string FormatHtml(string? text)
    {
        var builder = new StringBuilder();
        foreach (var run in InlineTags.ToRuns(text))
        {
            var encoded = WebUtility.HtmlEncode(InlineTags.Unescape(run.Text));
            if (run.Bold)
            {
                builder.Append("<strong>");
            }

            if (run.Italic)
            {
                builder.Append("<em>");
            }

            if (run.Underline)
            {
                builder.Append("<u>");
            }

            builder.Append(encoded);

            if (run.Underline)
            {
                builder.Append("</u>");
            }

            if (run.Italic)
            {
                builder.Append("</em>");
            }

            if (run.Bold)
            {
                builder.Append("</strong>");
            }
        }

        return builder.ToString();
    }

    private static Table BuildTable(IReadOnlyList<Segment> segments)
    {
        var table = new Table(
            new TableProperties(new TableBorders
            {
                TopBorder = new TopBorder { Val = BorderValues.Single, Size = 4 },
                BottomBorder = new BottomBorder { Val = BorderValues.Single, Size = 4 },
                LeftBorder = new LeftBorder { Val = BorderValues.Single, Size = 4 },
                RightBorder = new RightBorder { Val = BorderValues.Single, Size = 4 },
                InsideHorizontalBorder = new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4 },
                InsideVerticalBorder = new InsideVerticalBorder { Val = BorderValues.Single, Size = 4 }
            }),
            new TableGrid(new GridColumn(), new GridColumn()));

        table.Append(new TableRow(HeaderCell("Original"), HeaderCell("Tradução")));
        foreach (var segment in segments)
        {
            table.Append(new TableRow(Cell(segment.Source), Cell(segment.EffectiveText)));
        }

        return table;
    }

    private static TableCell HeaderCell(string text)
    {
        var paragraph = new Paragraph();
        paragraph.Append(new Run(new RunProperties(new Bold()), new Text(text)));
        return new TableCell(paragraph);
    }

    private static TableCell Cell(string text)
    {
        var paragraph = new Paragraph();
        AppendRuns(paragraph, text);
        return new TableCell(paragraph);
    }

    private static void AppendLabeledParagraph(Body body, string label, string text)
    {
        var paragraph = new Paragraph();
        paragraph.Append(new Run(new RunProperties(new Bold()), new Text(label + ": ")));
        AppendRuns(paragraph, text);
        body.Append(paragraph);
    }

    private static void AppendRuns(Paragraph paragraph, string? text)
    {
        foreach (var run in InlineTags.ToRuns(text))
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
    }
}
