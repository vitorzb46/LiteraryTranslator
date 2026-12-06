namespace LiteraryTranslator.Core.Services;

public sealed record TranslationResult(bool Success, string? Target, string? Error)
{
    public static TranslationResult Ok(string target) => new(true, target, null);

    public static TranslationResult Fail(string error) => new(false, null, error);
}

/// <summary>A machine-translation source (LLM provider or MyMemory fallback).</summary>
public interface ITranslator
{
    Task<TranslationResult> TranslateAsync(string source, CancellationToken cancellationToken = default);
}
