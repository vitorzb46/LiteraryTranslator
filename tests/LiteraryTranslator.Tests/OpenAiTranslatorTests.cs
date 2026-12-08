using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class OpenAiTranslatorTests
{
    private sealed class FakeChatClient : IChatCompletionClient
    {
        public string? SystemPrompt { get; private set; }

        public string? UserPrompt { get; private set; }

        public ChatCompletionResult Result { get; set; } = new(true, "Olá", 100, 50, 40, null);

        public Task<ChatCompletionResult> CompleteAsync(
            string systemPrompt,
            string userPrompt,
            CancellationToken cancellationToken = default)
        {
            SystemPrompt = systemPrompt;
            UserPrompt = userPrompt;
            return Task.FromResult(Result);
        }
    }

    [Fact]
    public async Task Translate_ReturnsTextAndUsage()
    {
        var client = new FakeChatClient();
        var translator = new OpenAiTranslator(client, "STABLE PREFIX");

        var result = await translator.TranslateAsync("Hello world.");

        Assert.True(result.Success);
        Assert.Equal("Olá", result.Target);
        Assert.Equal(100, result.PromptTokens);
        Assert.Equal(50, result.CompletionTokens);
        Assert.Equal(40, result.CachedTokens);
        Assert.Equal("STABLE PREFIX", client.SystemPrompt);
        Assert.Contains("Hello world.", client.UserPrompt);
    }

    [Fact]
    public async Task Translate_FailureOrEmptyTargetReturnsError()
    {
        var client = new FakeChatClient { Result = new(false, null, 0, 0, 0, "HTTP 401") };
        var translator = new OpenAiTranslator(client, "STABLE PREFIX");

        var failed = await translator.TranslateAsync("Hello.");
        Assert.False(failed.Success);
        Assert.Equal("HTTP 401", failed.Error);

        client.Result = new(true, "   ", 1, 1, 0, null);
        Assert.False((await translator.TranslateAsync("Hello.")).Success);
    }
}
