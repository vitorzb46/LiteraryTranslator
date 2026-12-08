using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class ProviderServiceTests : IDisposable
{
    private sealed class InMemoryCredentialStore : ICredentialStore
    {
        public Dictionary<string, string> Items { get; } = new(StringComparer.OrdinalIgnoreCase);

        public void Save(string target, string secret) => Items[target] = secret;

        public string? Read(string target) => Items.TryGetValue(target, out var value) ? value : null;

        public void Delete(string target) => Items.Remove(target);
    }

    private readonly TestDatabase _test = new();
    private readonly InMemoryCredentialStore _credentials = new();
    private readonly ProviderService _service;

    public ProviderServiceTests()
    {
        _service = new ProviderService(new LlmProviderRepository(_test.Db), _credentials);
    }

    public void Dispose() => _test.Dispose();

    [Fact]
    public void Save_WritesTheKeyToTheCredentialStoreAndNotToSqlite()
    {
        var provider = Provider("OpenAI", "gpt-4o");

        Assert.True(_service.Save(provider, "sk-secret"));

        Assert.Equal("sk-secret", _credentials.Items["LiteraryTranslator/OpenAI"]);
        Assert.True(_service.HasKey(provider));
        Assert.Equal(ProviderService.Mask, _service.MaskedKey(provider));
        Assert.False(DbContains("sk-secret"));
    }

    [Fact]
    public void SetActive_KeepsOnlyOneProviderActive()
    {
        var first = Provider("OpenAI", "gpt-4o");
        var second = Provider("DeepSeek", "deepseek-chat");
        _service.Save(first, "a");
        _service.Save(second, "b");

        _service.SetActive(second.Id);

        Assert.Equal(second.Id, _service.GetActive()!.Id);
        Assert.False(_service.GetAll().Single(provider => provider.Id == first.Id).IsActive);
    }

    [Fact]
    public void Save_RejectsEmptyFieldsAndDuplicateNames()
    {
        Assert.False(_service.Save(new LlmProvider { Name = "", Endpoint = "x", Model = "m" }, "k"));
        Assert.False(_service.Save(new LlmProvider { Name = "A", Endpoint = "", Model = "m" }, "k"));
        Assert.False(_service.Save(new LlmProvider { Name = "A", Endpoint = "x", Model = "" }, "k"));

        Assert.True(_service.Save(Provider("OpenAI", "gpt-4o"), "k"));
        Assert.False(_service.Save(Provider("OpenAI", "gpt-4o-mini"), "k2"));
    }

    [Fact]
    public void Rename_MovesTheCredentialToTheNewTarget()
    {
        var provider = Provider("OpenAI", "gpt-4o");
        _service.Save(provider, "k");
        provider.Name = "OpenAI 2";

        Assert.True(_service.Save(provider, null));
        Assert.True(_service.HasKey(provider));
        Assert.False(_credentials.Items.ContainsKey("LiteraryTranslator/OpenAI"));
    }

    [Fact]
    public void RenameCaseOnly_KeepsTheKey()
    {
        var provider = Provider("OpenAI", "gpt-4o");
        _service.Save(provider, "k");

        provider.Name = "openai";

        Assert.True(_service.Save(provider, null));
        Assert.True(_service.HasKey(provider));
        Assert.Equal("k", _credentials.Items["LiteraryTranslator/openai"]);
    }

    [Fact]
    public void Save_RejectsNamesThatDifferOnlyInCase()
    {
        Assert.True(_service.Save(Provider("Alpha", "m"), null));

        Assert.False(_service.Save(Provider("alpha", "m"), null));
    }

    [Fact]
    public void Delete_UsesThePersistedName()
    {
        var provider = Provider("OpenAI", "gpt-4o");
        _service.Save(provider, "k");
        provider.Name = "stale";

        _service.Delete(provider);

        Assert.False(_credentials.Items.ContainsKey("LiteraryTranslator/OpenAI"));
    }

    [Fact]
    public void SavingAnActiveProvider_KeepsOnlyOneActive()
    {
        var first = Provider("A", "m");
        first.IsActive = true;
        var second = Provider("B", "m");
        second.IsActive = true;

        Assert.True(_service.Save(first, null));
        Assert.True(_service.Save(second, null));

        Assert.Single(_service.GetAll(), provider => provider.IsActive);
    }

    [Fact]
    public void Delete_RemovesTheProviderAndItsKey()
    {
        var provider = Provider("OpenAI", "gpt-4o");
        _service.Save(provider, "k");

        _service.Delete(provider);

        Assert.Empty(_service.GetAll());
        Assert.False(_credentials.Items.ContainsKey("LiteraryTranslator/OpenAI"));
    }

    private static LlmProvider Provider(string name, string model) => new()
    {
        Name = name,
        Endpoint = "https://api.openai.com/v1",
        Model = model,
        InputPricePerMillion = 5,
        OutputPricePerMillion = 15
    };

    private bool DbContains(string needle)
    {
        using var connection = _test.Db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT name FROM llm_providers
            UNION ALL SELECT endpoint FROM llm_providers
            UNION ALL SELECT model FROM llm_providers
            UNION ALL SELECT value FROM app_settings;
            """;
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            if (reader.GetString(0).Contains(needle, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
