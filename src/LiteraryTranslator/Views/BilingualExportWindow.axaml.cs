using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using LiteraryTranslator.ViewModels;

namespace LiteraryTranslator.Views;

public partial class BilingualExportWindow : Window
{
    public BilingualExportWindow() => InitializeComponent();

    private EditorViewModel? ViewModel => DataContext as EditorViewModel;

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();

    private async void OnExport(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        var isDocx = viewModel.SelectedBilingualFormat == "DOCX";
        var extension = isDocx ? "docx" : "html";
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Exportar bilíngue",
            SuggestedFileName = $"bilingue.{extension}",
            DefaultExtension = extension,
            FileTypeChoices = new[]
            {
                new FilePickerFileType(isDocx ? "Word" : "HTML") { Patterns = new[] { "*." + extension } }
            }
        });

        if (file?.TryGetLocalPath() is not { } path)
        {
            return;
        }

        if (viewModel.ExportBilingual(path).Success)
        {
            Close();
        }
    }
}
