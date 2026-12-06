namespace LiteraryTranslator.Core.Services;

/// <summary>
/// S4-2/17/21: sends the stable prompt prefix and the current segment to an OpenAI-compatible
/// provider through an <see cref="IChatCompletionClient"/>, propagating the token usage.
/// </summary>
public sealed class OpenAiTranslator : ITranslator
{
    private readonly IChatCompletionClient _client;
    private readonly string _stablePrefix;

    public OpenAiTranslator(IChatCompletionClient client, string stablePrefix)
    {
        _client = client;
        _stablePrefix = stablePrefix;
    }

    public async Task<TranslationResult> TranslateAsync(string source, CancellationToken cancellationToken = default)
    {
        var completion = await _client.CompleteAsync(
            _stablePrefix,
            $"Segment: {source}\nReturn only the translation.",
            cancellationToken);

        if (!completion.Success)
        {
            return TranslationResult.Fail(completion.Error ?? "Falha na chamada da LLM.");
        }

        if (string.IsNullOrWhiteSpace(completion.Text))
        {
            return TranslationResult.Fail("A LLM retornou uma tradução vazia.");
        }

        return TranslationResult.Ok(
            completion.Text,
            completion.PromptTokens,
            completion.CompletionTokens,
            completion.CachedTokens);
    }
}
