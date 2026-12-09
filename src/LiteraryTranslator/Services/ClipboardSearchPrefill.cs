namespace LiteraryTranslator.Services;

/// <summary>Decides whether the last copied text is recent and suitable for the search box.</summary>
public static class ClipboardSearchPrefill
{
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(2);

    public static bool ShouldPrefill(string? text, DateTimeOffset copiedAt, DateTimeOffset now)
        => !string.IsNullOrWhiteSpace(text)
           && !text.Contains('\n')
           && now - copiedAt <= Window;
}
