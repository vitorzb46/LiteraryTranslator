using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;

namespace LiteraryTranslator.ViewModels;

public partial class ProvidersViewModel : ObservableObject
{
    private readonly ProviderService _providers;
    private readonly AppSettingsRepository _settings;

    [ObservableProperty]
    private LlmProvider? _selectedProvider;

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private string _endpoint = string.Empty;

    [ObservableProperty]
    private string _model = string.Empty;

    [ObservableProperty]
    private string _inputPrice = string.Empty;

    [ObservableProperty]
    private string _outputPrice = string.Empty;

    [ObservableProperty]
    private string _apiKey = string.Empty;

    [ObservableProperty]
    private string _maskedKey = string.Empty;

    [ObservableProperty]
    private bool _isEditing;

    [ObservableProperty]
    private bool _isOffline;

    [ObservableProperty]
    private string _email = string.Empty;

    [ObservableProperty]
    private string _currencySymbol = "US$";

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private bool _hasError;

    public ProvidersViewModel(ProviderService providers, AppSettingsRepository settings)
    {
        _providers = providers;
        _settings = settings;
        IsOffline = settings.Get("offline") == "true";
        Email = settings.Get("mymemory_email") ?? string.Empty;
        CurrencySymbol = settings.Get("currency_symbol") ?? "US$";
        Reload();
    }

    public ObservableCollection<LlmProvider> Providers { get; } = new();

    public void Reload()
    {
        Providers.Clear();
        foreach (var provider in _providers.GetAll())
        {
            Providers.Add(provider);
        }

        if (SelectedProvider is not null)
        {
            MaskedKey = _providers.MaskedKey(SelectedProvider);
        }
    }

    partial void OnSelectedProviderChanged(LlmProvider? value)
        => MaskedKey = value is null ? string.Empty : _providers.MaskedKey(value);

    [RelayCommand]
    private void New()
    {
        SelectedProvider = null;
        Name = string.Empty;
        Endpoint = string.Empty;
        Model = string.Empty;
        InputPrice = string.Empty;
        OutputPrice = string.Empty;
        ApiKey = string.Empty;
        MaskedKey = string.Empty;
        IsEditing = true;
        ErrorMessage = null;
    }

    [RelayCommand]
    private void Edit()
    {
        if (SelectedProvider is null)
        {
            return;
        }

        Name = SelectedProvider.Name;
        Endpoint = SelectedProvider.Endpoint;
        Model = SelectedProvider.Model;
        InputPrice = SelectedProvider.InputPricePerMillion.ToString("0.####");
        OutputPrice = SelectedProvider.OutputPricePerMillion.ToString("0.####");
        ApiKey = string.Empty; // never load the stored key into the form
        MaskedKey = _providers.MaskedKey(SelectedProvider);
        IsEditing = true;
        ErrorMessage = null;
    }

    [RelayCommand]
    private void CancelEdit()
    {
        IsEditing = false;
        ErrorMessage = null;
    }

    [RelayCommand]
    private void Save()
    {
        if (string.IsNullOrWhiteSpace(Name) ||
            string.IsNullOrWhiteSpace(Endpoint) ||
            string.IsNullOrWhiteSpace(Model))
        {
            ErrorMessage = "Nome, endpoint e modelo são obrigatórios.";
            return;
        }

        var input = ParsePrice(InputPrice);
        var output = ParsePrice(OutputPrice);
        if (double.IsNaN(input) || double.IsInfinity(input) || input < 0 ||
            double.IsNaN(output) || double.IsInfinity(output) || output < 0)
        {
            ErrorMessage = "Os preços devem ser números não negativos.";
            return;
        }

        var provider = SelectedProvider ?? new LlmProvider();
        provider.Name = Name.Trim();
        provider.Endpoint = Endpoint.Trim();
        provider.Model = Model.Trim();
        provider.InputPricePerMillion = input;
        provider.OutputPricePerMillion = output;

        if (!_providers.Save(provider, string.IsNullOrWhiteSpace(ApiKey) ? null : ApiKey))
        {
            ErrorMessage = "Não foi possível salvar (nome duplicado?).";
            return;
        }

        SavePreferences();
        ApiKey = string.Empty;
        IsEditing = false;
        SelectedProvider = provider;
        Reload();
    }

    [RelayCommand]
    private void SaveSettings()
    {
        SavePreferences();
        ErrorMessage = null;
    }

    [RelayCommand]
    private void SetActive()
    {
        if (SelectedProvider is null)
        {
            return;
        }

        _providers.SetActive(SelectedProvider.Id);
        Reload();
    }

    [RelayCommand]
    private void Delete()
    {
        if (SelectedProvider is null)
        {
            return;
        }

        _providers.Delete(SelectedProvider);
        SelectedProvider = null;
        IsEditing = false;
        Reload();
    }

    private static double ParsePrice(string text)
    {
        // Accept "0.15" and "0,15" regardless of the UI culture.
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var invariant))
        {
            return invariant;
        }

        return double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out var current) ? current : 0;
    }

    private void SavePreferences()
    {
        _settings.Set("offline", IsOffline ? "true" : "false");
        _settings.Set("mymemory_email", Email.Trim());
        _settings.Set(
            "currency_symbol",
            string.IsNullOrWhiteSpace(CurrencySymbol) ? "US$" : CurrencySymbol.Trim());
    }

    partial void OnErrorMessageChanged(string? value) => HasError = !string.IsNullOrEmpty(value);
}
