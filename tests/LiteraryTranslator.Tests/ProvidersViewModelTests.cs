using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using LiteraryTranslator.ViewModels;
using System.Globalization;
using Xunit;

namespace LiteraryTranslator.Tests;

public class ProvidersViewModelTests : IDisposable
{
    private sealed class InMemoryCredentialStore : ICredentialStore
    {
        public Dictionary<string, string> Items { get; } = new(StringComparer.Ordinal);

        public void Save(string target, string secret) => Items[target] = secret;

        public string? Read(string target) => Items.TryGetValue(target, out var value) ? value : null;

        public void Delete(string target) => Items.Remove(target);
    }

    private readonly TestDatabase _test = new();
    private readonly InMemoryCredentialStore _credentials = new();
    private readonly ProvidersViewModel _vm;

    public ProvidersViewModelTests()
    {
        _vm = new ProvidersViewModel(
            new ProviderService(new LlmProviderRepository(_test.Db), _credentials),
            new AppSettingsRepository(_test.Db));
    }

    public void Dispose() => _test.Dispose();

    [Fact]
    public void SavePreferences_PersistsTheCurrencySymbol()
    {
        _vm.CurrencySymbol = "R$";

        _vm.SaveSettingsCommand.Execute(null);

        Assert.Equal("R$", new AppSettingsRepository(_test.Db).Get("currency_symbol"));
    }

    private void Fill(string name) 
    {
        _vm.NewCommand.Execute(null);
        _vm.Name = name;
        _vm.Endpoint = "https://api.openai.com/v1";
        _vm.Model = "gpt-4o";
        _vm.InputPrice = "5";
        _vm.OutputPrice = "15";
        _vm.ApiKey = "sk-secret";
    }

    [Fact]
    public void Save_WritesTheKeyAndShowsOnlyTheMask()
    {
        Fill("OpenAI");
        _vm.SaveCommand.Execute(null);

        Assert.Single(_vm.Providers);
        Assert.Equal(ProviderService.Mask, _vm.MaskedKey);
        Assert.Equal("sk-secret", _credentials.Items["LiteraryTranslator/OpenAI"]);
        Assert.Equal(string.Empty, _vm.ApiKey);
    }

    [Fact]
    public void Edit_NeverLoadsTheStoredKey()
    {
        Fill("OpenAI");
        _vm.SaveCommand.Execute(null);
        _vm.SelectedProvider = _vm.Providers[0];

        _vm.EditCommand.Execute(null);

        Assert.Equal(string.Empty, _vm.ApiKey);
        Assert.Equal(ProviderService.Mask, _vm.MaskedKey);
    }

    [Fact]
    public void Save_ParsesDecimalPricesInvariantly()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("pt-BR");
        try
        {
            _vm.NewCommand.Execute(null);
            _vm.Name = "OpenAI";
            _vm.Endpoint = "https://api.openai.com/v1";
            _vm.Model = "gpt-4o";
            _vm.InputPrice = "0.15";
            _vm.OutputPrice = "0.60";

            _vm.SaveCommand.Execute(null);

            Assert.Equal(0.15, _vm.Providers[0].InputPricePerMillion, 6);
            Assert.Equal(0.60, _vm.Providers[0].OutputPricePerMillion, 6);

            _vm.NewCommand.Execute(null);
            _vm.Name = "OpenAI-B";
            _vm.Endpoint = "https://api.openai.com/v1";
            _vm.Model = "gpt-4o";
            _vm.InputPrice = "0,15";
            _vm.OutputPrice = "0,60";

            _vm.SaveCommand.Execute(null);

            Assert.Equal(0.15, _vm.Providers[1].InputPricePerMillion, 6);
            Assert.Equal(0.60, _vm.Providers[1].OutputPricePerMillion, 6);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Save_RejectsNegativePrices()
    {
        _vm.NewCommand.Execute(null);
        _vm.Name = "OpenAI";
        _vm.Endpoint = "https://api.openai.com/v1";
        _vm.Model = "gpt-4o";
        _vm.InputPrice = "-1";

        _vm.SaveCommand.Execute(null);

        Assert.True(_vm.HasError);
        Assert.Empty(_vm.Providers);
    }

    [Fact]
    public void SaveSettings_PersistsOfflineAndEmail()
    {
        _vm.IsOffline = true;
        _vm.Email = "me@example.com";

        _vm.SaveSettingsCommand.Execute(null);

        var settings = new AppSettingsRepository(_test.Db);
        Assert.Equal("true", settings.Get("offline"));
        Assert.Equal("me@example.com", settings.Get("mymemory_email"));
    }

    [Fact]
    public void SetActive_And_Delete_UpdateTheList()
    {
        Fill("A");
        _vm.SaveCommand.Execute(null);
        Fill("B");
        _vm.SaveCommand.Execute(null);

        _vm.SelectedProvider = _vm.Providers.Single(provider => provider.Name == "B");
        _vm.SetActiveCommand.Execute(null);
        Assert.Single(_vm.Providers, provider => provider.IsActive);
        Assert.True(_vm.Providers.Single(provider => provider.Name == "B").IsActive);

        _vm.DeleteCommand.Execute(null);
        Assert.Single(_vm.Providers);
    }
}
