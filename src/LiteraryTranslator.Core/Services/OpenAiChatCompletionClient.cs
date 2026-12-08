using System.ClientModel;
using System.ClientModel.Primitives;
using OpenAI;
using OpenAI.Chat;

namespace LiteraryTranslator.Core.Services;

/// <summary>
/// S4-2/21: the OpenAI adapter. The endpoint is custom so any OpenAI-compatible provider (OpenAI,
/// DeepSeek, OpenRouter, Ollama, …) can be used; the usage numbers, including the cached input
/// tokens, come back from the provider response. The transport is shared by the whole process;
/// each client keeps its own key and endpoint.
/// </summary>
public sealed class OpenAiChatCompletionClient : IChatCompletionClient
{
    private static readonly HttpClient SharedHttpClient = new(
        new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            MaxConnectionsPerServer = 32
        },
        disposeHandler: true)
    {
        // NetworkTimeout is enforced by the SDK's retry pipeline; the HttpClient cap would override it.
        Timeout = System.Threading.Timeout.InfiniteTimeSpan
    };

    private static readonly HttpClientPipelineTransport SharedTransport = new(SharedHttpClient);

    private readonly OpenAIClient _client;
    private readonly string _model;

    public OpenAiChatCompletionClient(string apiKey, string endpoint, string model)
    {
        var options = new OpenAIClientOptions
        {
            Endpoint = new Uri(endpoint),
            NetworkTimeout = TimeSpan.FromSeconds(100),
            Transport = SharedTransport
        };
        _client = new OpenAIClient(new ApiKeyCredential(apiKey), options);
        _model = model;
    }

    public async Task<ChatCompletionResult> CompleteAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var chat = _client.GetChatClient(_model);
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
