using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Wordprocessing;

namespace LiteraryTranslator.Core.Services;

/// <summary>Builds the formatted OpenXML runs shared by the plain and bilingual DOCX exporters.</summary>
internal static class DocxRuns
{
    public static void AppendRuns(Paragraph paragraph, string? text)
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
