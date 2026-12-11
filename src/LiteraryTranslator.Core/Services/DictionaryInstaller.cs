using System.Security.Cryptography;

namespace LiteraryTranslator.Core.Services;

public enum DictionaryStatus
{
    Installed,
    Available,
    Unavailable
}

public sealed record DictionaryInstallResult(bool Success, string? Error);

/// <summary>
/// S8: downloads the Hunspell pair for a language into the dictionary folder. Files are written
/// as <c>.tmp</c>, checked (byte size + SHA-256) and only then renamed, so a failed download never
/// leaves a half-installed dictionary behind.
/// </summary>
public sealed class DictionaryInstaller
{
    private const int BufferSize = 81920;

    private readonly string _dictionaryDirectory;
    private readonly HttpClient _http;
    private readonly IReadOnlyList<DictionaryEntry> _entries;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public DictionaryInstaller(
        string dictionaryDirectory,
        HttpClient http,
        IReadOnlyList<DictionaryEntry>? entries = null)
    {
        _dictionaryDirectory = dictionaryDirectory;
        _http = http;
        _entries = entries ?? DictionaryCatalog.Entries;
    }

    public DictionaryStatus GetStatus(string? tag)
    {
        var normalized = LanguageCatalog.Normalize(tag);
        if (normalized.Length == 0 || !IsSafeTag(normalized))
        {
            return DictionaryStatus.Unavailable;
        }

        if (FindFile(normalized, ".dic") is not null && FindFile(normalized, ".aff") is not null)
        {
            return DictionaryStatus.Installed;
        }

        return FindEntry(normalized) is not null ? DictionaryStatus.Available : DictionaryStatus.Unavailable;
    }

    public async Task<DictionaryInstallResult> InstallAsync(
        string? tag,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        var normalized = LanguageCatalog.Normalize(tag);
        if (normalized.Length == 0 || !IsSafeTag(normalized))
        {
            return Fail("Idioma inválido.");
        }

        if (GetStatus(normalized) == DictionaryStatus.Installed)
        {
            return new DictionaryInstallResult(true, null);
        }

        var entry = FindEntry(normalized);
        if (entry is null)
        {
            return Fail($"Sem dicionário para {normalized}.");
        }

        if (!IsHttps(entry.DicUrl) || !IsHttps(entry.AffUrl))
        {
            return Fail($"Falha ao baixar o dicionário {normalized}: as URLs do catálogo precisam usar HTTPS.");
        }

        var finalDic = Path.Combine(_dictionaryDirectory, normalized + ".dic");
        var finalAff = Path.Combine(_dictionaryDirectory, normalized + ".aff");
        var tempDic = finalDic + ".tmp";
        var tempAff = finalAff + ".tmp";
        var acquired = false;

        try
        {
            await _gate.WaitAsync(ct).ConfigureAwait(false);
            acquired = true;

            // Another install may have finished while this one waited for the gate.
            if (GetStatus(normalized) == DictionaryStatus.Installed)
            {
                return new DictionaryInstallResult(true, null);
            }

            Directory.CreateDirectory(_dictionaryDirectory);

            try
            {
                var total = entry.DicSize + entry.AffSize;
                progress?.Report(0);

                await DownloadAsync(
                    entry.DicUrl, tempDic, entry.DicSize, entry.DicSha256,
                    progress, 0, total, ct).ConfigureAwait(false);
                await DownloadAsync(
                    entry.AffUrl, tempAff, entry.AffSize, entry.AffSha256,
                    progress, entry.DicSize, total, ct).ConfigureAwait(false);
                progress?.Report(1);

                var movedDic = false;
                var movedAff = false;
                try
                {
                    File.Move(tempDic, finalDic, overwrite: true);
                    movedDic = true;
                    File.Move(tempAff, finalAff, overwrite: true);
                    movedAff = true;
                }
                catch
                {
                    // Do not leave one half of the pair behind.
                    if (movedDic)
                    {
                        TryDelete(finalDic);
                    }

                    if (movedAff)
                    {
                        TryDelete(finalAff);
                    }

                    throw;
                }

                return new DictionaryInstallResult(true, null);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return Fail("Download cancelado.");
            }
            catch (Exception exception)
            {
                return Fail($"Falha ao baixar o dicionário {normalized}: {exception.Message}");
            }
            finally
            {
                TryDelete(tempDic);
                TryDelete(tempAff);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return Fail("Download cancelado.");
        }
        finally
        {
            if (acquired)
            {
                _gate.Release();
            }
        }
    }

    /// <summary>
    /// Manual fallback: the user picked a Hunspell pair. No hash is available, so only presence,
    /// non-empty files and the copy itself are validated.
    /// </summary>
    public DictionaryInstallResult Import(string? tag, string dicPath, string affPath)
    {
        var normalized = LanguageCatalog.Normalize(tag);
        if (normalized.Length == 0 || !IsSafeTag(normalized))
        {
            return Fail("Idioma inválido.");
        }

        if (ValidateSource(dicPath, ".dic") is { } dicError)
        {
            return Fail(dicError);
        }

        if (ValidateSource(affPath, ".aff") is { } affError)
        {
            return Fail(affError);
        }

        _gate.Wait();
        try
        {
            Directory.CreateDirectory(_dictionaryDirectory);

            var finalDic = Path.Combine(_dictionaryDirectory, normalized + ".dic");
            var finalAff = Path.Combine(_dictionaryDirectory, normalized + ".aff");
            var tempDic = finalDic + ".tmp";
            var tempAff = finalAff + ".tmp";
            var movedDic = false;
            var movedAff = false;

            try
            {
                File.Copy(dicPath, tempDic, overwrite: true);
                File.Copy(affPath, tempAff, overwrite: true);
                File.Move(tempDic, finalDic, overwrite: true);
                movedDic = true;
                File.Move(tempAff, finalAff, overwrite: true);
                movedAff = true;
                return new DictionaryInstallResult(true, null);
            }
            catch (Exception exception)
            {
                if (movedDic)
                {
                    TryDelete(finalDic);
                }

                if (movedAff)
                {
                    TryDelete(finalAff);
                }

                return Fail($"Falha ao importar o dicionário {normalized}: {exception.Message}");
            }
            finally
            {
                TryDelete(tempDic);
                TryDelete(tempAff);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task DownloadAsync(
        string url,
        string path,
        long expectedSize,
        string expectedHash,
        IProgress<double>? progress,
        long completed,
        long total,
        CancellationToken ct)
    {
        using var response = await _http
            .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"HTTP {(int)response.StatusCode} para {url}.");
        }

        var finalUri = response.RequestMessage?.RequestUri;
        if (finalUri is null ||
            !string.Equals(finalUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            throw new HttpRequestException("o servidor redirecionou a conexão para fora do HTTPS.");
        }

        long written;
        await using (var source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
        await using (var destination = new FileStream(
                         path, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize, useAsync: true))
        {
            var buffer = new byte[BufferSize];
            written = 0;
            int read;
            while ((read = await source.ReadAsync(buffer.AsMemory(), ct).ConfigureAwait(false)) > 0)
            {
                await destination.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                written += read;

                if (written > expectedSize)
                {
                    throw new InvalidDataException(
                        $"tamanho maior que o esperado ({expectedSize} bytes).");
                }

                if (total > 0)
                {
                    progress?.Report(Math.Clamp((completed + written) / (double)total, 0d, 1d));
                }
            }
        }

        if (written != expectedSize)
        {
            throw new InvalidDataException($"tamanho {written} bytes, esperado {expectedSize} bytes.");
        }

        await VerifyHashAsync(path, expectedHash, ct).ConfigureAwait(false);
    }

    private static async Task VerifyHashAsync(string path, string expectedHash, CancellationToken ct)
    {
        await using var stream = File.OpenRead(path);
        var actual = Convert.ToHexString(await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false));
        if (!actual.Equals(expectedHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"hash SHA-256 não confere (obtido {actual}).");
        }
    }

    private DictionaryEntry? FindEntry(string normalized)
    {
        foreach (var entry in _entries)
        {
            if (entry.Tag.Equals(normalized, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        return null;
    }

    /// <summary>Same resolution as <see cref="SpellCheckService"/>: canonical, hyphen/underscore and base tag.</summary>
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

    private static string? ValidateSource(string path, string extension)
    {
        if (!File.Exists(path))
        {
            return $"Arquivo {extension} não encontrado: {path}";
        }

        return new FileInfo(path).Length == 0 ? $"Arquivo {extension} vazio: {path}" : null;
    }

    private static bool IsHttps(string url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

    /// <summary>The tag becomes a file name, so it must not escape the dictionary directory.</summary>
    private static bool IsSafeTag(string tag)
        => tag is not "." and not ".."
           && tag.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
           && !tag.Contains('/')
           && !tag.Contains('\\');

    private static DictionaryInstallResult Fail(string error) => new(false, error);

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Cleanup of a temp file must never hide the real install error.
        }
    }
}
