using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using LiteraryTranslator.Core.Services;
using LiteraryTranslator.ViewModels;

namespace LiteraryTranslator.Views;

public partial class EditorView : UserControl
{
    public EditorView() => InitializeComponent();

    private async void OnImportClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not EditorViewModel viewModel)
        {
            return;
        }

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
        {
            return;
        }

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Importar capítulo (.txt)",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Texto") { Patterns = new[] { "*.txt" } }
            }
        });

        if (files.Count == 0)
        {
            return;
        }

        var localPath = files[0].TryGetLocalPath();
        if (localPath is null)
        {
            return;
        }

        var result = DocumentImporter.ReadTxt(localPath);
        if (!result.Success)
        {
            viewModel.ErrorMessage = result.Error;
            return;
        }

        var title = System.IO.Path.GetFileNameWithoutExtension(localPath);
        viewModel.ImportChapter(title, result.Text!);
    }
}
