using AgentFrameworkToolkit.OpenAI;
using OpenAI.Chat;

namespace LiteraryTranslator.Core.Services;

/// <summary>
/// S4-2/21: the AgentFrameworkToolkit.OpenAI adapter. The endpoint is custom so any OpenAI-compatible
/// provider (OpenAI, DeepSeek, OpenRouter, Ollama, …) can be used; the usage numbers, including the
/// cached input tokens, come back from the provider response.
/// </summary>
public sealed class OpenAiChatCompletionClient : IChatCompletionClient
{
    private readonly OpenAIConnection _connection;
    private readonly string _model;

    public OpenAiChatCompletionClient(string apiKey, string endpoint, string model)
    {
        _connection = new OpenAIConnection(apiKey)
        {
            Endpoint = endpoint
        };
        _model = model;
    }

    public async Task<ChatCompletionResult> CompleteAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var client = _connection.GetClient(_ => { });
            var chat = client.GetChatClient(_model);
            var messages = new ChatMessage[]
            {
                new SystemChatMessage(systemPrompt),
                new UserChatMessage(userPrompt)
            };

            var completion = await chat.CompleteChatAsync(messages, new ChatCompletionOptions(), cancellationToken);
            var value = completion.Value;
            var text = value.Content.Count > 0 ? value.Content[0].Text : null;
            var usage = value.Usage;

            return new ChatCompletionResult(
                true,
                text,
                (int)(usage?.InputTokenCount ?? 0),
                (int)(usage?.OutputTokenCount ?? 0),
                (int)(usage?.InputTokenDetails?.CachedTokenCount ?? 0),
                null);
        }
        catch (Exception exception)
        {
            return new ChatCompletionResult(false, null, 0, 0, 0, exception.Message);
        }
    }
}
