using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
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

    private void OnEditClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not ProvidersViewModel viewModel || !viewModel.EditCommand.CanExecute(null))
        {
            return;
        }

        viewModel.EditCommand.Execute(null);
        // The form becomes visible in this layout pass; focus after it.
        Dispatcher.UIThread.Post(() => NameBox.Focus());
    }
}
