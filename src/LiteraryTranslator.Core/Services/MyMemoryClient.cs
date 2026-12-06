using System.Text;
using System.Text.Json;

namespace LiteraryTranslator.Core.Services;

/// <summary>
/// S4-24..33: MyMemory fallback. The query is capped at 500 bytes, the daily quota is charged before
/// the request, and a missing provider falls back here only when offline mode is off (the caller
/// enforces that).
/// </summary>
public sealed class MyMemoryClient : ITranslator
{
    public const int MaxQueryBytes = 500;

    private readonly HttpClient _http;
    private readonly MyMemoryQuota _quota;
    private readonly Func<string?> _email;
    private readonly string _sourceLanguage;
    private readonly string _targetLanguage;

    public MyMemoryClient(
        HttpClient http,
        MyMemoryQuota quota,
        Func<string?> email,
        string sourceLanguage,
        string targetLanguage)
    {
        _http = http;
        _quota = quota;
        _email = email;
        _sourceLanguage = sourceLanguage;
        _targetLanguage = targetLanguage;
    }

    public async Task<TranslationResult> TranslateAsync(string source, CancellationToken cancellationToken = default)
    {
        var query = TruncateToBytes(source, MaxQueryBytes);
        // S4-28 counts characters, not UTF-8 bytes (the 500-byte cap above is a separate limit).
        if (!_quota.TryConsume(_email(), query.Length, out var error))
        {
            return TranslationResult.Fail(error!);
        }

        var url = $"get?q={Uri.EscapeDataString(query)}&langpair={Uri.EscapeDataString($"{_sourceLanguage}|{_targetLanguage}")}";
        var email = _email();
        if (!string.IsNullOrWhiteSpace(email))
        {
            url += $"&de={Uri.EscapeDataString(email)}";
        }

        try
        {
            using var response = await _http.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return TranslationResult.Fail($"MyMemory respondeu HTTP {(int)response.StatusCode}.");
            }

            var payload = await response.Content.ReadAsStringAsync(cancellationToken);
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;

            var status = ReadStatus(root);
            if (status != 200)
            {
                var details = root.TryGetProperty("responseDetails", out var detail) ? detail.GetString() : null;
                return TranslationResult.Fail(details ?? $"MyMemory respondeu {status}.");
            }

            var translated = root.TryGetProperty("responseData", out var data) &&
                             data.TryGetProperty("translatedText", out var text)
                ? text.GetString()
                : null;

            return string.IsNullOrWhiteSpace(translated)
                ? TranslationResult.Fail("MyMemory não retornou tradução.")
                : TranslationResult.Ok(translated);
        }
        catch (Exception exception)
        {
            return TranslationResult.Fail($"Falha ao chamar o MyMemory: {exception.Message}");
        }
    }

    /// <summary>S4-27: truncates at a rune boundary so the UTF-8 query never exceeds 500 bytes.</summary>
    public static string TruncateToBytes(string text, int maxBytes)
    {
        if (Encoding.UTF8.GetByteCount(text) <= maxBytes)
        {
            return text;
        }

        var builder = new StringBuilder();
        var bytes = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            var chunk = rune.ToString();
            var length = Encoding.UTF8.GetByteCount(chunk);
            if (bytes + length > maxBytes)
            {
                break;
            }

            builder.Append(chunk);
            bytes += length;
        }

        return builder.ToString();
    }

    private static int ReadStatus(JsonElement root)
    {
        if (!root.TryGetProperty("responseStatus", out var status))
        {
            return 200;
        }

        return status.ValueKind switch
        {
            JsonValueKind.Number => status.GetInt32(),
            JsonValueKind.String => int.TryParse(status.GetString(), out var value) ? value : 200,
            _ => 200
        };
    }
}
