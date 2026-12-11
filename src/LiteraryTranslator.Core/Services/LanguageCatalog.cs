namespace LiteraryTranslator.Core.Services;

public sealed record LanguageOption(string Tag, string DisplayName);

/// <summary>
/// S8: the languages offered by the New Project dialog. Tags are canonical BCP-47; loose input
/// (<c>pt_BR</c>, <c>en</c>, <c>xx_YY</c>) is normalized here so the rest of the app only sees
/// one spelling per language.
/// </summary>
public static class LanguageCatalog
{
    public static IReadOnlyList<LanguageOption> All { get; } =
    [
        new("pt-BR", "Português (Brasil)"),
        new("pt-PT", "Português (Portugal)"),
        new("en-US", "Inglês (EUA)"),
        new("en-GB", "Inglês (Reino Unido)"),
        new("es-ES", "Espanhol"),
        new("fr-FR", "Francês"),
        new("de-DE", "Alemão"),
        new("it-IT", "Italiano"),
        new("nl-NL", "Holandês"),
        new("pl-PL", "Polonês"),
        new("ru-RU", "Russo"),
        new("ja-JP", "Japonês"),
        new("zh-CN", "Chinês (simplificado)"),
        new("tr-TR", "Turco"),
        new("uk-UA", "Ucraniano"),
        new("ro-RO", "Romeno")
    ];

    private static readonly Dictionary<string, LanguageOption> ByTag =
        All.ToDictionary(option => option.Tag, StringComparer.OrdinalIgnoreCase);

    /// <summary>Base-language codes that do not identify a single catalog variant.</summary>
    private static readonly Dictionary<string, string> BaseAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pt"] = "pt-BR",
        ["en"] = "en-US",
        ["es"] = "es-ES",
        ["fr"] = "fr-FR",
        ["de"] = "de-DE",
        ["it"] = "it-IT",
        ["nl"] = "nl-NL",
        ["pl"] = "pl-PL",
        ["ru"] = "ru-RU",
        ["ja"] = "ja-JP",
        ["zh"] = "zh-CN",
        ["tr"] = "tr-TR",
        ["uk"] = "uk-UA",
        ["ro"] = "ro-RO"
    };

    public static string Normalize(string? tag)
    {
        var value = (tag ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            return string.Empty;
        }

        if (ByTag.TryGetValue(value, out var known))
        {
            return known.Tag;
        }

        var hyphenated = value.Replace('_', '-');
        if (ByTag.TryGetValue(hyphenated, out known))
        {
            return known.Tag;
        }

        return BaseAliases.TryGetValue(hyphenated, out var alias) ? alias : hyphenated;
    }

    public static LanguageOption? Find(string? tag)
    {
        var normalized = Normalize(tag);
        return normalized.Length > 0 && ByTag.TryGetValue(normalized, out var option) ? option : null;
    }
}
