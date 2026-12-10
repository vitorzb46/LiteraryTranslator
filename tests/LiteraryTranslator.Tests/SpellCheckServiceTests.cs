using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class SpellCheckServiceTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "lt-spell-" + Guid.NewGuid().ToString("N"));

    public SpellCheckServiceTests()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(Path.Combine(_directory, "pt-BR.aff"), "SET UTF-8\n");
        File.WriteAllText(Path.Combine(_directory, "pt-BR.dic"), "4\ncasa\nmundo\ntag\nA\n");
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    [Fact]
    public void Check_FindsUnknownWordsAndIgnoresInlineTagsAndEscapes()
    {
        var service = new SpellCheckService(_directory);

        var result = service.Check("<b>casa</b> &lt;tag&gt; mundoo", "pt-BR");

        Assert.True(result.Available);
        var error = Assert.Single(result.Errors);
        Assert.Equal("mundoo", error.Word);
        Assert.Equal(24, error.Start);
    }

    [Fact]
    public void Check_WithoutADictionary_IsUnavailable()
    {
        var service = new SpellCheckService(_directory);

        var result = service.Check("casa", "fr-FR");

        Assert.False(result.Available);
        Assert.Contains("não instalado", result.Error);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Check_BecomesAvailableAfterTheDictionaryIsInstalled()
    {
        var directory = Path.Combine(Path.GetTempPath(), "lt-spell-late-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        try
        {
            var service = new SpellCheckService(directory);
            Assert.False(service.Check("casa", "pt-BR").Available);

            File.WriteAllText(Path.Combine(directory, "pt-BR.aff"), "SET UTF-8\n");
            File.WriteAllText(Path.Combine(directory, "pt-BR.dic"), "1\ncasa\n");

            Assert.True(service.Check("casa", "pt-BR").Available);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void Suggest_ReturnsAtMostFiveSuggestions()
    {
        var service = new SpellCheckService(_directory);

        var suggestions = service.Suggest("pt-BR", "mundoo", 5);

        Assert.Equal(new[] { "mundo" }, suggestions);
    }

    [Fact]
    public void AddWord_MakesTheWordKnownAndPersistsIt()
    {
        var service = new SpellCheckService(_directory);
        Assert.Single(service.Check("mundoo", "pt-BR").Errors);

        Assert.True(service.AddWord("pt-BR", "mundoo"));
        Assert.Empty(service.Check("mundoo", "pt-BR").Errors);
        Assert.True(File.Exists(Path.Combine(_directory, "custom-pt_BR.txt")));

        var reloaded = new SpellCheckService(_directory);
        Assert.Empty(reloaded.Check("mundoo", "pt-BR").Errors);
    }
}
