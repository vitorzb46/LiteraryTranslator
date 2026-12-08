using System.ClientModel.Primitives;
using System.Reflection;
using LiteraryTranslator.Core.Services;
using OpenAI;
using Xunit;

namespace LiteraryTranslator.Tests;

public class OpenAiChatCompletionClientTests
{
    [Fact]
    public void ClientsUseTheSameSharedTransport()
    {
        var first = new OpenAiChatCompletionClient("k1", "http://localhost/v1", "m1");
        var second = new OpenAiChatCompletionClient("k2", "http://localhost/v1", "m2");

        Assert.Same(TransportOf(first), TransportOf(second));
    }

    private static PipelineTransport? TransportOf(OpenAiChatCompletionClient adapter)
    {
        var client = typeof(OpenAiChatCompletionClient)
            .GetField("_client", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(adapter)!;
        var options = typeof(OpenAIClient)
            .GetField("_options", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(client)!;
        return (PipelineTransport?)options.GetType().GetProperty("Transport")!.GetValue(options);
    }
}
