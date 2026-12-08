using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace LiteraryTranslator.Core.Services;

/// <summary>
/// Reads a .docx into the segment text format: one paragraph per block and inline
/// bold/italic/underline as <c>&lt;b&gt;</c>/<c>&lt;i&gt;</c>/<c>&lt;u&gt;</c> tags (AD-001).
/// Unsupported formatting (strike, super/subscript) keeps the text and drops the formatting.
/// </summary>
public static class DocxImporter
{
    public static ImportResult ReadDocx(string path)
    {
        if (!File.Exists(path))
        {
            return ImportResult.Fail("Arquivo não encontrado.");
        }

        try
        {
            using var document = WordprocessingDocument.Open(path, false);
            var body = document.MainDocumentPart?.Document?.Body;
            if (body is null)
            {
                return ImportResult.Fail("O documento não tem corpo.");
            }

            var paragraphs = new List<string>();
            foreach (var paragraph in body.Descendants<Paragraph>())
            {
                var text = ReadParagraph(paragraph);
                if (!string.IsNullOrWhiteSpace(text))
                {
                    paragraphs.Add(text);
                }
            }

            if (paragraphs.Count == 0)
            {
                return ImportResult.Fail("O documento está vazio.");
            }

            return ImportResult.Ok(string.Join("\n\n", paragraphs));
        }
        catch (Exception exception)
        {
            return ImportResult.Fail($"Não foi possível ler o .docx: {exception.Message}");
        }
    }

    private static string ReadParagraph(Paragraph paragraph)
    {
        var builder = new StringBuilder();
        foreach (var run in paragraph.Descendants<Run>())
        {
            // Walk the run's children in order: a soft break (<w:br/>) and a tab (<w:tab/>)
            // are not text nodes, but dropping them glues words together.
            var text = new StringBuilder();
            foreach (var child in run.ChildElements)
            {
                switch (child)
                {
                    case Text node:
                        text.Append(node.Text);
                        break;
                    case Break:
                        text.Append('\n');
                        break;
                    case TabChar:
                        text.Append('\t');
                        break;
                }
            }

            if (text.Length == 0)
            {
                continue;
            }

            var escaped = InlineTags.Escape(text.ToString());
            var properties = run.RunProperties;
            var bold = IsOn(properties?.Bold);
            var italic = IsOn(properties?.Italic);
            var underline = properties?.Underline?.Val is { } value && value.Value != UnderlineValues.None;

            var wrapped = escaped;
            if (bold)
            {
                wrapped = $"<b>{wrapped}</b>";
            }

            if (italic)
            {
                wrapped = $"<i>{wrapped}</i>";
            }

            if (underline)
            {
                wrapped = $"<u>{wrapped}</u>";
            }

            builder.Append(wrapped);
        }

        return builder.ToString();
    }

    private static bool IsOn(OnOffType? value)
        => value is not null && (value.Val is null || value.Val.Value);
}
