namespace LiteraryTranslator.Core.Services;

public sealed record TranslationResult(
    bool Success,
    string? Target,
    string? Error,
    int PromptTokens = 0,
    int CompletionTokens = 0,
    int CachedTokens = 0)
{
    public static TranslationResult Ok(
        string target,
        int promptTokens = 0,
        int completionTokens = 0,
        int cachedTokens = 0)
        => new(true, target, null, promptTokens, completionTokens, cachedTokens);

    public static TranslationResult Fail(string error) => new(false, null, error);
}

/// <summary>A machine-translation source (LLM provider or MyMemory fallback).</summary>
public interface ITranslator
{
    Task<TranslationResult> TranslateAsync(string source, CancellationToken cancellationToken = default);
}
