using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class BilingualExporterTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "lt-bilingual-" + Guid.NewGuid().ToString("N"));

    public BilingualExporterTests() => Directory.CreateDirectory(_directory);

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    private static Segment Make(int ordinal, string source, string target)
        => new() { Id = ordinal + 1, Ordinal = ordinal, Source = source, Target = target };

    [Fact]
    public void Html_SideBySide_HasTwoColumnsAndInlineFormatting()
    {
        var path = Path.Combine(_directory, "side.html");
        var segments = new[] { Make(0, "Hello <b>world</b> &lt;ok&gt;", "Olá <i>mundo</i>") };

        var result = BilingualExporter.ExportHtml(segments, path, BilingualLayout.SideBySide);

        Assert.True(result.Success);
        var html = File.ReadAllText(path);
        Assert.Contains("<table", html);
        Assert.Contains("<th>Original</th>", html);
        Assert.Contains("<th>Tradução</th>", html);
        Assert.Contains("<strong>world</strong>", html);
        Assert.Contains("<em>mundo</em>", html);
        Assert.Contains("&lt;ok&gt;", html);
        Assert.DoesNotContain("<ok>", html);
    }

    [Fact]
    public void Export_UsesTheSourceWhenTheTargetIsEmpty()
    {
        var path = Path.Combine(_directory, "empty-target.html");
        var segments = new[] { Make(0, "Original", "") };

        Assert.True(BilingualExporter.ExportHtml(segments, path, BilingualLayout.SideBySide).Success);
        var html = File.ReadAllText(path);

        // Header + original cell + the empty target now showing the source (AD-021).
        Assert.Contains("<tr><td>Original</td><td>Original</td></tr>", html);
    }

    [Fact]
    public void Html_Interleaved_StacksEachPairWithLabels()
    {
        var path = Path.Combine(_directory, "interleaved.html");
        var segments = new[] { Make(0, "One", "Um"), Make(1, "Two", "Dois") };

        var result = BilingualExporter.ExportHtml(segments, path, BilingualLayout.Interleaved);

        Assert.True(result.Success);
        var html = File.ReadAllText(path);
        Assert.DoesNotContain("<table", html);
        Assert.Contains("Original:", html);
        Assert.Contains("Tradução:", html);
        Assert.True(html.IndexOf("One", StringComparison.Ordinal) < html.IndexOf("Um", StringComparison.Ordinal));
        Assert.True(html.IndexOf("Um", StringComparison.Ordinal) < html.IndexOf("Two", StringComparison.Ordinal));
    }

    [Fact]
    public void Docx_SideBySide_HasATwoColumnTableWithFormattedRuns()
    {
        var path = Path.Combine(_directory, "side.docx");
        var segments = new[] { Make(0, "Hello <b>world</b>", "Olá <i>mundo</i>") };

        var result = BilingualExporter.ExportDocx(segments, path, BilingualLayout.SideBySide);

        Assert.True(result.Success);
        using var document = WordprocessingDocument.Open(path, false);
        var table = document.MainDocumentPart!.Document!.Body!.Elements<Table>().Single();
        var rows = table.Elements<TableRow>().ToList();
        Assert.Equal(2, rows.Count);
        Assert.Equal(2, rows[0].Elements<TableCell>().Count());
        Assert.Equal("Original", rows[0].Elements<TableCell>().First().InnerText);
        Assert.Contains("world", rows[1].InnerText);
        Assert.Contains("mundo", rows[1].InnerText);
        Assert.Contains(rows[1].Descendants<Run>(),
            run => run.RunProperties?.Bold is not null && run.InnerText == "world");
        Assert.Contains(rows[1].Descendants<Run>(),
            run => run.RunProperties?.Italic is not null && run.InnerText == "mundo");
    }

    [Fact]
    public void Docx_Interleaved_AlternatesOriginalAndTranslation()
    {
        var path = Path.Combine(_directory, "interleaved.docx");
        var segments = new[] { Make(0, "One", "Um") };

        var result = BilingualExporter.ExportDocx(segments, path, BilingualLayout.Interleaved);

        Assert.True(result.Success);
        using var document = WordprocessingDocument.Open(path, false);
        var paragraphs = document.MainDocumentPart!.Document!.Body!.Elements<Paragraph>()
            .Select(paragraph => paragraph.InnerText)
            .ToList();
        Assert.Equal(2, paragraphs.Count);
        Assert.StartsWith("Original:", paragraphs[0]);
        Assert.Contains("One", paragraphs[0]);
        Assert.StartsWith("Tradução:", paragraphs[1]);
        Assert.Contains("Um", paragraphs[1]);
    }

    [Fact]
    public void Export_BlocksUnpairedTagsAndWritesNoFile()
    {
        foreach (var layout in new[] { BilingualLayout.SideBySide, BilingualLayout.Interleaved })
        {
            var html = Path.Combine(_directory, $"bad-{layout}.html");
            var docx = Path.Combine(_directory, $"bad-{layout}.docx");
            var segments = new[] { Make(0, "<b>unclosed", "ok") };

            var htmlResult = BilingualExporter.ExportHtml(segments, html, layout);
            var docxResult = BilingualExporter.ExportDocx(segments, docx, layout);

            Assert.False(htmlResult.Success);
            Assert.False(docxResult.Success);
            Assert.Equal("Tags não pareadas ou cruzadas nos segmentos: 1.", htmlResult.Error);
            Assert.Equal("Tags não pareadas ou cruzadas nos segmentos: 1.", docxResult.Error);
            Assert.False(File.Exists(html));
            Assert.False(File.Exists(docx));
        }
    }
}
