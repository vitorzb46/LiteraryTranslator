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
