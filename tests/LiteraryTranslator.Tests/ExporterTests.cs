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
            var text = File.ReadAllText(path);
            Assert.Contains("Olá mundo <3", text);
            Assert.Contains("Segundo.", text);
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
    public void DocxExport_BlocksUnpairedTags()
    {
        var segments = new List<Segment> { new() { Ordinal = 0, Target = "<b>Olá" } };

        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".docx");
        try
        {
            var result = DocxExporter.Export(segments, path);

            Assert.False(result.Success);
            Assert.Contains("Tags", result.Error);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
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
