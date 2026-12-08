using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class DocumentImporterTests
{
    [Fact]
    public void ReadTxt_ReturnsText()
    {
        var path = System.IO.Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "Parágrafo A\n\nParágrafo B");
            var result = DocumentImporter.ReadTxt(path);

            Assert.True(result.Success);
            Assert.Equal("Parágrafo A\n\nParágrafo B", result.Text);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ReadTxt_EscapesLiteralAngleBrackets()
    {
        var path = System.IO.Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "1 < 2 > 0");
            var result = DocumentImporter.ReadTxt(path);

            Assert.True(result.Success);
            Assert.Equal("1 &lt; 2 &gt; 0", result.Text);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ReadTxt_EmptyFileFails()
    {
        var path = System.IO.Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "   \n \n");
            var result = DocumentImporter.ReadTxt(path);

            Assert.False(result.Success);
            Assert.Contains("vazio", result.Error);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ReadTxt_MissingFileFails()
    {
        var result = DocumentImporter.ReadTxt(System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid() + ".txt"));

        Assert.False(result.Success);
        Assert.Equal("Arquivo não encontrado.", result.Error);
    }
}
