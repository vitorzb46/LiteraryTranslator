using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class ExporterTests
{
    [Fact]
    public void TxtExport_StripsTagsAndUnescapes()
    {
        var segments = new List<Segment>
        {
            new() { Ordinal = 0, Target = "Olá <b>mundo</b> &lt;3" },
            new() { Ordinal = 1, Target = "Segundo." }
        };

        var path = Path.GetTempFileName();
        try
        {
            var result = TxtExporter.Export(segments, path);

            Assert.True(result.Success);
            Assert.Equal("Olá mundo <3\n\nSegundo.", File.ReadAllText(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void DocxExport_RoundTripsFormatting()
    {
        var segments = new List<Segment> { new() { Ordinal = 0, Target = "Olá <b>mundo</b> &lt;3" } };

        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".docx");
        try
        {
            var result = DocxExporter.Export(segments, path);
            Assert.True(result.Success);

            var imported = DocxImporter.ReadDocx(path);
            Assert.True(imported.Success);
            Assert.Contains("<b>mundo</b>", imported.Text);
            Assert.Contains("&lt;3", imported.Text);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void DocxExport_KeepsItalicAndUnderline()
    {
        var segments = new List<Segment> { new() { Ordinal = 0, Target = "a<i>b</i><u>c</u>" } };

        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".docx");
        try
        {
            var result = DocxExporter.Export(segments, path);
            Assert.True(result.Success);

            var imported = DocxImporter.ReadDocx(path);
            Assert.True(imported.Success);
            Assert.Contains("<i>b</i>", imported.Text);
            Assert.Contains("<u>c</u>", imported.Text);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void DocxExport_BlocksUnpairedTags()
    {
        var segments = new List<Segment> { new() { Ordinal = 0, Target = "<b>Olá" } };

        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".docx");
        try
        {
            var result = DocxExporter.Export(segments, path);

            Assert.False(result.Success);
            Assert.Equal("Tags não pareadas ou cruzadas nos segmentos: 1.", result.Error);
            Assert.False(File.Exists(path));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void TxtExport_UsesTheSourceWhenTargetIsEmpty()
    {
        var segments = new List<Segment>
        {
            new() { Ordinal = 0, Source = "Olá <b>mundo</b>", Target = "" }
        };

        var path = Path.GetTempFileName();
        try
        {
            var result = TxtExporter.Export(segments, path);

            Assert.True(result.Success);
            Assert.Contains("Olá mundo", File.ReadAllText(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void DocxRoundtrip_ThroughImportAndExportWithoutEditing()
    {
        using var test = new TestDatabase();
        var project = new Project { Name = "Obra" };
        new ProjectService(new ProjectRepository(test.Db), new ProjectResourceRepository(test.Db))
            .Create(project, null, null);

        var sourcePath = WriteDocx(
            ("Olá ", false, false, false, false),
            ("mundo", true, false, false, false));
        var outputPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".docx");
        try
        {
            var imported = DocxImporter.ReadDocx(sourcePath);
            Assert.True(imported.Success);

            var chapter = new ChapterImportService(new ChapterRepository(test.Db), new SegmentRepository(test.Db))
                .Import(project.Id, "Cap", imported.Text!, SegmentationMode.Paragraphs);
            var rows = new SegmentRepository(test.Db).GetByChapter(chapter.Id);

            var result = DocxExporter.Export(rows, outputPath);
            Assert.True(result.Success);

            var roundtrip = DocxImporter.ReadDocx(outputPath);
            Assert.True(roundtrip.Success);
            Assert.Contains("<b>mundo</b>", roundtrip.Text);
        }
        finally
        {
            File.Delete(sourcePath);
            if (File.Exists(outputPath)) File.Delete(outputPath);
        }
    }

    private static string WriteDocx(params (string Text, bool Bold, bool Italic, bool Underline, bool Strike)[] runs)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".docx");
        using var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
        var main = document.AddMainDocumentPart();
        main.Document = new Document(new Body());
        var body = main.Document.Body!;

        var paragraph = new Paragraph();
        foreach (var (text, bold, italic, underline, strike) in runs)
        {
            var properties = new RunProperties();
            if (bold) properties.Append(new Bold());
            if (italic) properties.Append(new Italic());
            if (underline) properties.Append(new Underline { Val = UnderlineValues.Single });
            if (strike) properties.Append(new Strike());

            var run = new Run();
            if (properties.HasChildren) run.Append(properties);
            run.Append(new Text(text) { Space = SpaceProcessingModeValues.Preserve });
            paragraph.Append(run);
        }

        body.Append(paragraph);
        main.Document.Save();
        return path;
    }

    [Fact]
    public void TxtExport_BlocksUnpairedTags()
    {
        var segments = new List<Segment> { new() { Ordinal = 0, Target = "<b>Olá" } };

        var path = Path.GetTempFileName();
        try
        {
            var result = TxtExporter.Export(segments, path);

            Assert.False(result.Success);
            Assert.Contains("Tags", result.Error);
            Assert.DoesNotContain("Olá", File.ReadAllText(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
