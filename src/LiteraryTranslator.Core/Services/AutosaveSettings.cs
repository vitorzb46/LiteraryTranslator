namespace LiteraryTranslator.Core.Services;

public static class AutosaveSettings
{
    public const int MinDebounceMs = 500;
    public const int MaxDebounceMs = 2000;
    public const int DefaultDebounceMs = 1500;

    public static bool IsValidDebounce(int milliseconds)
        => milliseconds is >= MinDebounceMs and <= MaxDebounceMs;
}
