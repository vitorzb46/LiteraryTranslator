using WeCantSpell.Hunspell;

namespace LiteraryTranslator.Core.Services;

public sealed record SpellError(string Word, int Start, int Length);

public sealed record SpellCheckResult(bool Available, string? Error, IReadOnlyList<SpellError> Errors);

/// <summary>
/// S8-1..4: Hunspell spell checking of the target text, ignoring the AD-001 inline tags and the
/// escaped literal angle brackets. Words added by the user persist in custom-&lt;lang&gt;.txt.
/// </summary>
public sealed class SpellCheckService
{
    private readonly string _dictionaryDirectory;
    private readonly Dictionary<string, WordList?> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _invalid = new(StringComparer.OrdinalIgnoreCase);

    public SpellCheckService(string dictionaryDirectory) => _dictionaryDirectory = dictionaryDirectory;

    public SpellCheckResult Check(string? text, string? language)
    {
        var wordList = Load(language, out var error);
        if (wordList is null)
        {
            return new SpellCheckResult(false, error, []);
        }

        var errors = new List<SpellError>();
        foreach (var (word, start, length) in Words(text))
        {
            if (!wordList.Check(word))
            {
                errors.Add(new SpellError(word, start, length));
            }
        }

        return new SpellCheckResult(true, null, errors);
    }

    public IReadOnlyList<string> Suggest(string? language, string? word, int max = 5)
    {
        var value = word?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return [];
        }

        var wordList = Load(language, out _);
        return wordList is null ? [] : [.. wordList.Suggest(value).Take(max)];
    }

    public bool AddWord(string? language, string? word)
    {
        var value = word?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        var wordList = Load(language, out _);
        if (wordList is null || !wordList.Add(value))
        {
            return false;
        }

        try
        {
            Directory.CreateDirectory(_dictionaryDirectory);
            File.AppendAllLines(
                Path.Combine(_dictionaryDirectory, "custom-" + SafeLanguage(language) + ".txt"),
                new[] { value });
        }
        catch
        {
            return false;
        }

        return true;
    }

    private WordList? Load(string? language, out string? error)
    {
        var normalized = (language ?? string.Empty).Trim();
        if (normalized.Length == 0)
        {
            error = "Idioma alvo não definido.";
            return null;
        }

        if (_cache.TryGetValue(normalized, out var cached) && cached is not null)
        {
            error = null;
            return cached;
        }

        if (_invalid.Contains(normalized))
        {
            error = $"Dicionário de {normalized} inválido.";
            return null;
        }

        var dictionary = FindFile(normalized, ".dic");
        var affix = FindFile(normalized, ".aff");
        if (dictionary is null || affix is null)
        {
            // No negative cache: a dictionary installed while the app is open must load on the
            // next check instead of showing "não instalado" until restart.
            error = $"Dicionário de {normalized} não instalado. " +
                    $"Coloque {normalized}.dic e {normalized}.aff em {_dictionaryDirectory}.";
            return null;
        }

        try
        {
            var wordList = WordList.CreateFromFiles(dictionary, affix);
            foreach (var custom in ReadCustom(normalized))
            {
                wordList.Add(custom);
            }

            _cache[normalized] = wordList;
            _invalid.Remove(normalized);
            error = null;
            return wordList;
        }
        catch (Exception exception)
        {
            _invalid.Add(normalized);
            error = $"Dicionário de {normalized} inválido: {exception.Message}";
            return null;
        }
    }

    private string? FindFile(string language, string extension)
    {
        var candidates = new[]
        {
            language,
            language.Replace('-', '_'),
            language.Replace('_', '-'),
            language.Split('-', '_')[0]
        };

        foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var path = Path.Combine(_dictionaryDirectory, candidate + extension);
            if (File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }

    private IEnumerable<string> ReadCustom(string language)
    {
        var path = Path.Combine(_dictionaryDirectory, "custom-" + SafeLanguage(language) + ".txt");
        return File.Exists(path) ? File.ReadAllLines(path) : [];
    }

    private static string SafeLanguage(string? language)
        => (language ?? string.Empty).Trim().Replace('-', '_');

    private static IEnumerable<(string Word, int Start, int Length)> Words(string? text)
    {
        var source = text ?? string.Empty;
        var index = 0;
        while (index < source.Length)
        {
            if (source[index] == '<')
            {
                var close = source.IndexOf('>', index + 1);
                if (close > 0)
                {
                    var tag = source[(index + 1)..close].TrimStart('/').Trim().ToLowerInvariant();
                    if (tag is "b" or "i" or "u")
                    {
                        index = close + 1;
                        continue;
                    }
                }
            }

            if (source[index] == '&' && index + 3 < source.Length)
            {
                var entity = source.Substring(index, 4);
                if (entity is "&lt;" or "&gt;")
                {
                    index += 4;
                    continue;
                }
            }

            if (char.IsLetter(source[index]))
            {
                var start = index;
                while (index < source.Length &&
                       (char.IsLetter(source[index]) ||
                        (source[index] == '\'' && index + 1 < source.Length && char.IsLetter(source[index + 1]))))
                {
                    index++;
                }

                yield return (source[start..index], start, index - start);
                continue;
            }

            index++;
        }
    }
}
