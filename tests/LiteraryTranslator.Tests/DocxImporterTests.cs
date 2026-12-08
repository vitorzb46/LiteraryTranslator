using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class DocxImporterTests
{
    [Fact]
    public void ReadDocx_ConvertsInlineFormattingToTags()
    {
        var path = WriteDocx(
            ("Hello ", false, false, false, false),
            ("world", true, false, false, false),
            ("!", false, false, false, false));

        try
        {
            var result = DocxImporter.ReadDocx(path);

            Assert.True(result.Success);
            Assert.Equal("Hello <b>world</b>!", result.Text);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ReadDocx_ConvertsItalicAndUnderline()
    {
        var path = WriteDocx(
            ("a", false, false, false, false),
            ("b", false, true, false, false),
            ("c", false, false, true, false));

        try
        {
            var result = DocxImporter.ReadDocx(path);

            Assert.True(result.Success);
            Assert.Equal("a<i>b</i><u>c</u>", result.Text);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ReadDocx_KeepsSoftBreaksAndTabs()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".docx");
        using (var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document))
        {
            var main = document.AddMainDocumentPart();
            main.Document = new Document(new Body());
            var paragraph = new Paragraph();
            var run = new Run();
            run.Append(new Text("red") { Space = SpaceProcessingModeValues.Preserve });
            run.Append(new Break());
            run.Append(new Text("Violets") { Space = SpaceProcessingModeValues.Preserve });
            run.Append(new TabChar());
            run.Append(new Text("blue") { Space = SpaceProcessingModeValues.Preserve });
            paragraph.Append(run);
            main.Document.Body!.Append(paragraph);
            main.Document.Save();
        }

        try
        {
            var result = DocxImporter.ReadDocx(path);

            Assert.True(result.Success);
            Assert.Equal("red\nViolets\tblue", result.Text);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ReadDocx_DropsUnsupportedFormattingButKeepsText()
    {
        var path = WriteDocx(("gone", false, false, false, true));

        try
        {
            var result = DocxImporter.ReadDocx(path);

            Assert.True(result.Success);
            Assert.Equal("gone", result.Text);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ReadDocx_EscapesLiteralAngleBrackets()
    {
        var path = WriteDocx(("1 < 2 > 0", false, false, false, false));

        try
        {
            var result = DocxImporter.ReadDocx(path);

            Assert.True(result.Success);
            Assert.Equal("1 &lt; 2 &gt; 0", result.Text);
        }
        finally
        {
            File.Delete(path);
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
}
