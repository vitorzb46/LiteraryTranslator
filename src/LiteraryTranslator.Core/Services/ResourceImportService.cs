using System.Xml;
using System.Xml.Linq;
using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

public sealed record ResourceImportResult(bool Success, int GlossaryEntries, int TmUnits, string? Error)
{
    public static ResourceImportResult Ok(int glossary, int tm) => new(true, glossary, tm, null);

    public static ResourceImportResult Fail(string error) => new(false, 0, 0, error);
}

/// <summary>
/// Imports a project's dictionary (TBX v2 / martif) and translation memory (TMX 1.4b) from a file.
/// This is the S1 "import a dictionary and/or translation memory" path; the richer TMX/TBX
/// validation lands with S5.
/// </summary>
public sealed class ResourceImportService
{
    private readonly GlossaryRepository _glossary;
    private readonly TmRepository _translationMemory;

    public ResourceImportService(GlossaryRepository glossary, TmRepository translationMemory)
    {
        _glossary = glossary;
        _translationMemory = translationMemory;
    }

    public ResourceImportResult ImportAuto(long projectId, string path, string sourceLanguage, string targetLanguage)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        return extension switch
        {
            ".tmx" => ImportTm(projectId, path, sourceLanguage, targetLanguage),
            ".tbx" => ImportGlossary(projectId, path, sourceLanguage, targetLanguage),
            _ => ResourceImportResult.Fail("Formato não suportado. Use .tmx (memória) ou .tbx (dicionário).")
        };
    }

    /// <summary>Parses the file and checks it is a TMX/TBX before any write.</summary>
    public ResourceImportResult Validate(string path)
    {
        try
        {
            var extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension is not (".tmx" or ".tbx"))
            {
                return ResourceImportResult.Fail("Formato não suportado. Use .tmx (memória) ou .tbx (dicionário).");
            }

            var document = LoadSecure(path);
            var root = document.Root?.Name.LocalName;
            return (extension, root) switch
            {
                (".tmx", "tmx") or (".tbx", "martif") => ResourceImportResult.Ok(0, 0),
                _ => ResourceImportResult.Fail($"O arquivo {Path.GetFileName(path)} não tem a raiz esperada.")
            };
        }
        catch (XmlException exception)
        {
            return ResourceImportResult.Fail(
                $"XML inválido em {Path.GetFileName(path)}: linha {exception.LineNumber}, coluna {exception.LinePosition}.");
        }
        catch (Exception exception)
        {
            return ResourceImportResult.Fail($"Falha ao validar {Path.GetFileName(path)}: {exception.Message}");
        }
    }

    /// <summary>
    /// Validates every file first and only then imports; a malformed file leaves the project untouched.
    /// </summary>
    public ResourceImportResult ImportMany(
        long projectId,
        IReadOnlyList<string> paths,
        string sourceLanguage,
        string targetLanguage)
    {
        if (paths.Count == 0)
        {
            return ResourceImportResult.Ok(0, 0);
        }

        foreach (var path in paths)
        {
            var validation = Validate(path);
            if (!validation.Success)
            {
                return validation;
            }
        }

        var glossary = 0;
        var tm = 0;
        foreach (var path in paths)
        {
            var result = ImportAuto(projectId, path, sourceLanguage, targetLanguage);
            if (!result.Success)
            {
                return result;
            }

            glossary += result.GlossaryEntries;
            tm += result.TmUnits;
        }

        return ResourceImportResult.Ok(glossary, tm);
    }

    public ResourceImportResult ImportTm(long projectId, string path, string sourceLanguage, string targetLanguage)
    {
        try
        {
            var document = LoadSecure(path);
            var units = new List<TmUnit>();

            foreach (var unit in document.Descendants("tu"))
            {
                var tuvs = unit.Elements("tuv").ToList();
                var source = FindTuvText(tuvs, sourceLanguage);
                var target = FindTuvText(tuvs, targetLanguage);

                if (source is null || target is null)
                {
                    if (tuvs.Count >= 2)
                    {
                        source ??= tuvs[0].Element("seg")?.Value;
                        target ??= tuvs[1].Element("seg")?.Value;
                    }
                }

                if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(target))
                {
                    continue;
                }

                units.Add(new TmUnit
                {
                    ProjectId = projectId,
                    Source = source.Trim(),
                    Target = target.Trim()
                });
            }

            _translationMemory.CreateMany(units);
            return ResourceImportResult.Ok(0, units.Count);
        }
        catch (XmlException exception)
        {
            // The document is parsed before any write, so an invalid XML leaves the project untouched.
            return ResourceImportResult.Fail(
                $"Falha ao importar TMX: XML inválido na linha {exception.LineNumber}, coluna {exception.LinePosition}.");
        }
        catch (Exception exception)
        {
            return ResourceImportResult.Fail($"Falha ao importar TMX: {exception.Message}");
        }
    }

    public ResourceImportResult ImportGlossary(long projectId, string path, string sourceLanguage, string targetLanguage)
    {
        try
        {
            var document = LoadSecure(path);
            var entries = new List<GlossaryEntry>();

            foreach (var termEntry in document.Descendants("termEntry"))
            {
                var langSets = termEntry.Elements("langSet").ToList();
                var source = FindTermText(langSets, sourceLanguage);
                var target = FindTermText(langSets, targetLanguage);

                if (source is null || target is null)
                {
                    if (langSets.Count >= 2)
                    {
                        source ??= FirstTerm(langSets[0]);
                        target ??= FirstTerm(langSets[1]);
                    }
                }

                if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(target))
                {
                    continue;
                }

                var note = FindTermNote(langSets, targetLanguage)
                           ?? termEntry.Elements("descrip").FirstOrDefault()?.Value;

                entries.Add(new GlossaryEntry
                {
                    ProjectId = projectId,
                    Source = source.Trim(),
                    Target = target.Trim(),
                    Note = note?.Trim() ?? string.Empty
                });
            }

            _glossary.CreateMany(entries);
            return ResourceImportResult.Ok(entries.Count, 0);
        }
        catch (XmlException exception)
        {
            return ResourceImportResult.Fail(
                $"Falha ao importar TBX: XML inválido na linha {exception.LineNumber}, coluna {exception.LinePosition}.");
        }
        catch (Exception exception)
        {
            return ResourceImportResult.Fail($"Falha ao importar TBX: {exception.Message}");
        }
    }

    private static XDocument LoadSecure(string path)
    {
        using var reader = XmlReader.Create(path, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null
        });

        return XDocument.Load(reader);
    }

    private static string? FindTuvText(IReadOnlyList<XElement> tuvs, string language)
    {
        var match = tuvs.FirstOrDefault(tuv => LanguageMatches((string?)tuv.Attribute(XNamespace.Xml + "lang"), language));
        return match?.Element("seg")?.Value;
    }

    private static string? FindTermText(IReadOnlyList<XElement> langSets, string language)
    {
        var match = langSets.FirstOrDefault(langSet => LanguageMatches((string?)langSet.Attribute(XNamespace.Xml + "lang"), language));
        return match is null ? null : FirstTerm(match);
    }

    private static string? FindTermNote(IReadOnlyList<XElement> langSets, string language)
    {
        var match = langSets.FirstOrDefault(langSet =>
            LanguageMatches((string?)langSet.Attribute(XNamespace.Xml + "lang"), language));
        return match?.Elements("tig").SelectMany(tig => tig.Elements("descrip")).FirstOrDefault()?.Value;
    }

    private static string? FirstTerm(XElement langSet)
        => langSet.Elements("tig").SelectMany(tig => tig.Elements("term")).FirstOrDefault()?.Value;

    private static bool LanguageMatches(string? candidate, string language)
    {
        if (string.IsNullOrWhiteSpace(candidate) || string.IsNullOrWhiteSpace(language))
        {
            return false;
        }

        static string Normalize(string value) => value.Replace('_', '-').Trim().ToLowerInvariant();

        var left = Normalize(candidate);
        var right = Normalize(language);
        return left == right || left.StartsWith(right + "-", StringComparison.Ordinal) || right.StartsWith(left + "-", StringComparison.Ordinal);
    }
}
