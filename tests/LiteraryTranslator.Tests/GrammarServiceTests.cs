using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class GrammarServiceTests
{
    private sealed class FakeClient(ChatCompletionResult result) : IChatCompletionClient
    {
        public int Calls { get; private set; }

        public string? LastUserPrompt { get; private set; }

        public Task<ChatCompletionResult> CompleteAsync(
            string systemPrompt,
            string userPrompt,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            LastUserPrompt = userPrompt;
            return Task.FromResult(result);
        }
    }

    [Fact]
    public async Task CheckAsync_SendsTheTargetAndReturnsTheSuggestions()
    {
        var client = new FakeClient(new ChatCompletionResult(true, "Sugestão: ...", 10, 5, 0, null));
        var service = new GrammarService(client);

        var result = await service.CheckAsync("Ele vaiu.", "pt-BR");

        Assert.True(result.Available);
        Assert.True(result.Success);
        Assert.Equal("Sugestão: ...", result.Message);
        Assert.Equal("Revise este texto em pt-BR:\n\nEle vaiu.", client.LastUserPrompt);
        Assert.Equal(1, client.Calls);
    }

    [Fact]
    public async Task CheckAsync_WithNoText_DoesNotCallTheClient()
    {
        var client = new FakeClient(new ChatCompletionResult(true, "x", 0, 0, 0, null));
        var service = new GrammarService(client);

        var result = await service.CheckAsync("   ", "pt-BR");

        Assert.False(result.Available);
        Assert.Equal("Nada para verificar.", result.Message);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task CheckAsync_WhenTheClientFails_ReturnsTheError()
    {
        var client = new FakeClient(new ChatCompletionResult(false, null, 0, 0, 0, "sem rede"));
        var service = new GrammarService(client);

        var result = await service.CheckAsync("texto", "pt-BR");

        Assert.True(result.Available);
        Assert.False(result.Success);
        Assert.Equal("sem rede", result.Message);
    }
}
