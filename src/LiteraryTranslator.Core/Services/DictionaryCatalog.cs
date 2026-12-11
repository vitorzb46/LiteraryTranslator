namespace LiteraryTranslator.Core.Services;

public sealed record DictionaryEntry(
    string Tag,
    string DicUrl,
    string AffUrl,
    string DicSha256,
    string AffSha256,
    long DicSize,
    long AffSize,
    string Version,
    string License,
    string LicenseUrl);

/// <summary>
/// Hunspell dictionaries that can be downloaded on demand. URLs are pinned to a LibreOffice
/// dictionaries commit so the SHA-256/size pairs below keep matching the bytes served.
/// </summary>
public static class DictionaryCatalog
{
    // Pinned to LibreOffice/dictionaries@79195b0 (2026-11-24).
    private const string Raw =
        "https://raw.githubusercontent.com/LibreOffice/dictionaries/79195b017e6d70151337856c59e7d13d311d6630";

    private const string Blob =
        "https://github.com/LibreOffice/dictionaries/blob/79195b017e6d70151337856c59e7d13d311d6630";

    public static IReadOnlyList<DictionaryEntry> Entries { get; } =
    [
        new(
            "pt-BR",
            Raw + "/pt_BR/pt_BR.dic",
            Raw + "/pt_BR/pt_BR.aff",
            "a38bfb26b68ece2834e79fe83e48d5792652970ace12db89d1b9674bf9933183",
            "21d8ad2a769a60e17e2b5ea4ef11d4d593a58b9e2a82d642ef82d6a4c5523865",
            4477695,
            979792,
            "3.2",
            "LGPL-3.0 / MPL",
            Blob + "/pt_BR/README_pt_BR.txt"),
        new(
            "en-US",
            Raw + "/en/en_US.dic",
            Raw + "/en/en_US.aff",
            "f0b1a234bd178bdd01875b2a392a9647f888b8fe879f79c52aae62c2759b3647",
            "e746c882dd6f303c2c46e7452804b9201115a6942cfeb15f18f8edf774d2e24e",
            551762,
            3205,
            "2024-01-29",
            "SCOWL (BSD-style)",
            Blob + "/en/README_en_US.txt")
    ];

    public static DictionaryEntry? Find(string? tag)
    {
        var normalized = LanguageCatalog.Normalize(tag);
        if (normalized.Length == 0)
        {
            return null;
        }

        foreach (var entry in Entries)
        {
            if (entry.Tag.Equals(normalized, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        return null;
    }
}
