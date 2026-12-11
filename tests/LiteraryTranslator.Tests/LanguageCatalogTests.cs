using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class LanguageCatalogTests
{
    [Theory]
    [InlineData("pt", "pt-BR")]
    [InlineData("pt_BR", "pt-BR")]
    [InlineData("pt_Br", "pt-BR")]
    [InlineData("PT-br", "pt-BR")]
    [InlineData("  pt_BR  ", "pt-BR")]
    [InlineData("en", "en-US")]
    [InlineData("en_US", "en-US")]
    [InlineData("en_GB", "en-GB")]
    [InlineData("es", "es-ES")]
    [InlineData("fr", "fr-FR")]
    [InlineData("de", "de-DE")]
    [InlineData("it", "it-IT")]
    [InlineData("xx_YY", "xx-YY")]
    [InlineData("unknown", "unknown")]
    public void Normalize_ReturnsTheCanonicalTag(string input, string expected)
    {
        Assert.Equal(expected, LanguageCatalog.Normalize(input));
    }

    [Fact]
    public void Normalize_NullOrBlankIsEmpty()
    {
        Assert.Equal(string.Empty, LanguageCatalog.Normalize(null));
        Assert.Equal(string.Empty, LanguageCatalog.Normalize("   "));
    }

    [Fact]
    public void All_HasUniqueTagsAndDisplayNames()
    {
        Assert.NotEmpty(LanguageCatalog.All);
        Assert.Equal(
            LanguageCatalog.All.Count,
            LanguageCatalog.All.Select(option => option.Tag).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        Assert.All(LanguageCatalog.All, option =>
        {
            Assert.False(string.IsNullOrWhiteSpace(option.Tag));
            Assert.False(string.IsNullOrWhiteSpace(option.DisplayName));
        });
    }

    [Fact]
    public void All_ContainsTheRequiredLanguages()
    {
        var required = new[]
        {
            "pt-BR", "pt-PT", "en-US", "en-GB", "es-ES", "fr-FR", "de-DE", "it-IT",
            "nl-NL", "pl-PL", "ru-RU", "ja-JP", "zh-CN", "tr-TR", "uk-UA", "ro-RO"
        };

        Assert.All(required, tag => Assert.NotNull(LanguageCatalog.Find(tag)));
    }

    [Fact]
    public void Find_ReturnsTheOptionOrNull()
    {
        Assert.Equal("Português (Brasil)", LanguageCatalog.Find("pt_BR")?.DisplayName);
        Assert.Equal("Inglês (EUA)", LanguageCatalog.Find("en_US")?.DisplayName);
        Assert.Null(LanguageCatalog.Find("xx-YY"));
        Assert.Null(LanguageCatalog.Find(string.Empty));
    }

    [Fact]
    public void DictionaryCatalog_EntriesReferenceValidLanguagesAndMetadata()
    {
        Assert.NotEmpty(DictionaryCatalog.Entries);

        Assert.All(DictionaryCatalog.Entries, entry =>
        {
            Assert.NotNull(LanguageCatalog.Find(entry.Tag));
            Assert.StartsWith("https://", entry.DicUrl);
            Assert.StartsWith("https://", entry.AffUrl);
            Assert.Equal(64, entry.DicSha256.Length);
            Assert.Equal(64, entry.AffSha256.Length);
            Assert.True(entry.DicSize > 0);
            Assert.True(entry.AffSize > 0);
            Assert.False(string.IsNullOrWhiteSpace(entry.Version));
            Assert.False(string.IsNullOrWhiteSpace(entry.License));
            Assert.StartsWith("https://", entry.LicenseUrl);
        });

        Assert.NotNull(DictionaryCatalog.Find("pt_BR"));
        Assert.NotNull(DictionaryCatalog.Find("en_US"));
    }
}
