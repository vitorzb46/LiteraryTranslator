namespace LiteraryTranslator.Core.Services;

public sealed record ChatCompletionResult(
    bool Success,
    string? Text,
    int PromptTokens,
    int CompletionTokens,
    int CachedTokens,
    string? Error);

/// <summary>A thin, testable seam over the OpenAI-compatible chat completion call.</summary>
public interface IChatCompletionClient
{
    Task<ChatCompletionResult> CompleteAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default);
}
