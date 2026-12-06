using Avalonia.Controls;
using Avalonia.Interactivity;
using LiteraryTranslator.ViewModels;

namespace LiteraryTranslator.Views;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    private async void OnProvidersClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var window = new ProvidersWindow(viewModel.ProviderSettings, viewModel.Settings);
        await window.ShowDialog(this);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.FlushActiveEditor();
        }

        base.OnClosing(e);
    }
}
