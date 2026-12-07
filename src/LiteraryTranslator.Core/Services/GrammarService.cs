namespace LiteraryTranslator.Core.Services;

public sealed record GrammarResult(bool Available, bool Success, string Message);

/// <summary>
/// S8-5/7: on-demand grammar review through the configured chat client. It is never called from the
/// typing path; the editor invokes it only from the "Gramática" button.
/// </summary>
public sealed class GrammarService
{
    private readonly IChatCompletionClient _client;

    public GrammarService(IChatCompletionClient client) => _client = client;

    public async Task<GrammarResult> CheckAsync(
        string? text,
        string targetLanguage,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new GrammarResult(false, false, "Nada para verificar.");
        }

        var system = $"Você é um revisor gramatical de prosa literária em {targetLanguage}. " +
                     "Liste problemas de gramática, concordância, pontuação e ortografia de forma concisa; " +
                     "não reescreva o texto inteiro e não traduza.";
        var user = $"Revise este texto em {targetLanguage}:\n\n{text}";

        var result = await _client.CompleteAsync(system, user, cancellationToken);
        if (!result.Success)
        {
            return new GrammarResult(true, false, result.Error ?? "Falha na verificação gramatical.");
        }

        return new GrammarResult(
            true,
            true,
            string.IsNullOrWhiteSpace(result.Text) ? "Nenhum problema encontrado." : result.Text);
    }
}
