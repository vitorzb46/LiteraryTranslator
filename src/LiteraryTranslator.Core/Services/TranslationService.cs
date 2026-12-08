using LiteraryTranslator.Core.Data;

namespace LiteraryTranslator.Core.Services;

public enum TranslationOutcomeKind
{
    Exact,
    Suggestion,
    Translated,
    Offline,
    Error
}

public sealed record TranslationOutcome(
    TranslationOutcomeKind Kind,
    string? Target,
    double Score,
    string? Message,
    int PromptTokens = 0,
    int CompletionTokens = 0,
    int CachedTokens = 0);

/// <summary>
/// S4-7..16: the translation path always consults the TM first. An exact match is reused, a fuzzy
/// match above the project threshold becomes a suggestion, and only a miss reaches the translator
/// (LLM or MyMemory). Offline mode forbids the network call.
/// </summary>
public sealed class TranslationService
{
    private readonly TmRepository _translationMemory;
    private readonly ITranslator? _llm;
    private readonly ITranslator? _myMemory;
    private readonly Func<bool> _isOffline;

    public TranslationService(TmRepository translationMemory, ITranslator? translator, Func<bool> isOffline)
        : this(translationMemory, translator, null, isOffline)
    {
    }

    public TranslationService(
        TmRepository translationMemory,
        ITranslator? llm,
        ITranslator? myMemory,
        Func<bool> isOffline)
    {
        _translationMemory = translationMemory;
        _llm = llm;
        _myMemory = myMemory;
        _isOffline = isOffline;
    }

    public async Task<TranslationOutcome> TranslateAsync(
        long projectId,
        string source,
        double threshold,
        CancellationToken cancellationToken = default)
    {
        var candidates = _translationMemory.Search(projectId, source, threshold, max: 1);
        if (candidates.Count > 0)
        {
            var best = candidates[0];
            if (best.Score >= 1.0)
            {
                // S4-38: the TM must not hand back an empty target either.
                return string.IsNullOrWhiteSpace(best.Target)
                    ? new TranslationOutcome(
                        TranslationOutcomeKind.Error,
                        null,
                        best.Score,
                        "A memória retornou uma tradução vazia.")
                    : new TranslationOutcome(TranslationOutcomeKind.Exact, best.Target, best.Score, null);
            }

            if (best.Score >= threshold)
            {
                return new TranslationOutcome(TranslationOutcomeKind.Suggestion, best.Target, best.Score, null);
            }
        }

        return await TranslateByMachineAsync(source, cancellationToken);
    }

    /// <summary>S4-16: "Nova tradução" skips the TM and goes straight to the machine translator.</summary>
    public async Task<TranslationOutcome> TranslateByMachineAsync(
        string source,
        CancellationToken cancellationToken = default)
    {
        if (_isOffline())
        {
            return new TranslationOutcome(
                TranslationOutcomeKind.Offline,
                null,
                0,
                "Tradução não disponível offline.");
        }

        // S4-24: no configured LLM, but MyMemory available, is not an error.
        var translator = _llm ?? _myMemory;
        if (translator is null)
        {
            return new TranslationOutcome(
                TranslationOutcomeKind.Error,
                null,
                0,
                "Nenhum provedor de tradução configurado.");
        }

        var result = await translator.TranslateAsync(source, cancellationToken);
        if (!result.Success)
        {
            return new TranslationOutcome(TranslationOutcomeKind.Error, null, 0, result.Error);
        }

        // S4-38: a failed/empty response must never produce an empty target.
        return string.IsNullOrWhiteSpace(result.Target)
            ? new TranslationOutcome(TranslationOutcomeKind.Error, null, 0, "O tradutor retornou uma tradução vazia.")
            : new TranslationOutcome(
                TranslationOutcomeKind.Translated,
                result.Target,
                0,
                null,
                result.PromptTokens,
                result.CompletionTokens,
                result.CachedTokens);
    }
}
