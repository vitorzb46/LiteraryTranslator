using Avalonia.Controls;
using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Services;
using LiteraryTranslator.ViewModels;

namespace LiteraryTranslator.Views;

public partial class ProvidersWindow : Window
{
    public ProvidersWindow() => InitializeComponent();

    public ProvidersWindow(ProviderService providers, AppSettingsRepository settings) : this()
    {
        DataContext = new ProvidersViewModel(providers, settings);
    }
}
