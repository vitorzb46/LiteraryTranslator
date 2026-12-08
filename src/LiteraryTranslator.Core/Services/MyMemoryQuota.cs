using LiteraryTranslator.Core.Data;

namespace LiteraryTranslator.Core.Services;

/// <summary>
/// S4-25..28/30..31: MyMemory's anonymous (5,000 chars/day) or e-mail (50,000 chars/day) quota,
/// accumulated in a window that resets at local midnight.
/// </summary>
public sealed class MyMemoryQuota
{
    public const int AnonymousLimit = 5_000;
    public const int EmailLimit = 50_000;
    public const double WarningRatio = 0.8;

    private const string Key = "mymemory_usage";
    private readonly AppSettingsRepository _settings;
    private readonly Func<DateTimeOffset> _now;
    private readonly object _gate = new();

    public MyMemoryQuota(AppSettingsRepository settings, Func<DateTimeOffset>? now = null)
    {
        _settings = settings;
        _now = now ?? (() => DateTimeOffset.Now);
    }

    public int LimitFor(string? email)
        => string.IsNullOrWhiteSpace(email) ? AnonymousLimit : EmailLimit;

    public int UsedToday()
    {
        lock (_gate)
        {
            var (date, used) = Read();
            return date == Today() ? used : 0;
        }
    }

    public int Remaining(string? email) => Math.Max(0, LimitFor(email) - UsedToday());

    public bool IsWarning(string? email) => UsedToday() >= LimitFor(email) * WarningRatio;

    public bool TryConsume(string? email, int characters, out string? error)
    {
        lock (_gate)
        {
            var today = Today();
            var (date, used) = Read();
            if (date != today)
            {
                used = 0;
            }

            if (used + characters > LimitFor(email))
            {
                error = "Limite diário do MyMemory atingido. Tente novamente após a meia-noite.";
                return false;
            }

            _settings.Set(Key, $"{today}|{used + characters}");
            error = null;
            return true;
        }
    }

    /// <summary>Gives the characters back when the request did not reach MyMemory.</summary>
    public void Refund(int characters)
    {
        if (characters <= 0)
        {
            return;
        }

        lock (_gate)
        {
            var today = Today();
            var (date, used) = Read();
            if (date != today)
            {
                return;
            }

            _settings.Set(Key, $"{today}|{Math.Max(0, used - characters)}");
        }
    }

    private string Today() => _now().ToString("yyyy-MM-dd");

    private (string Date, int Used) Read()
    {
        var value = _settings.Get(Key);
        if (string.IsNullOrEmpty(value))
        {
            return (string.Empty, 0);
        }

        var parts = value.Split('|');
        return parts.Length == 2 && int.TryParse(parts[1], out var used)
            ? (parts[0], used)
            : (string.Empty, 0);
    }
}
