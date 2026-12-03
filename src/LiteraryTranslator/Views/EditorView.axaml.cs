using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using LiteraryTranslator.Core.Services;
using LiteraryTranslator.ViewModels;

namespace LiteraryTranslator.Views;

public partial class EditorView : UserControl
{
    public EditorView() => InitializeComponent();

    private void OnBold(object? sender, RoutedEventArgs e) => Wrap("b");

    private void OnItalic(object? sender, RoutedEventArgs e) => Wrap("i");

    private void OnUnderline(object? sender, RoutedEventArgs e) => Wrap("u");

    private void Wrap(string tag)
    {
        if (DataContext is not EditorViewModel viewModel)
        {
            return;
        }

        var start = TargetBox.SelectionStart;
        var length = TargetBox.SelectionEnd - start;
        var caret = viewModel.WrapSelection(tag, start, length);

        TargetBox.Focus();
        TargetBox.CaretIndex = Math.Clamp(caret, 0, TargetBox.Text?.Length ?? 0);
    }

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
            Title = "Importar capítulo (.txt, .docx)",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Texto e Word") { Patterns = new[] { "*.txt", "*.docx" } }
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

        var result = DocumentImporter.Read(localPath);
        if (!result.Success)
        {
            viewModel.ErrorMessage = result.Error;
            return;
        }

        var title = System.IO.Path.GetFileNameWithoutExtension(localPath);
        viewModel.ImportChapter(title, result.Text!);
    }

    private async void OnExportTxt(object? sender, RoutedEventArgs e)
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

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Exportar capítulo (.txt)",
            DefaultExtension = "txt",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("Texto") { Patterns = new[] { "*.txt" } }
            }
        });

        var path = file?.TryGetLocalPath();
        if (path is null)
        {
            return;
        }

        var result = viewModel.ExportTxt(path);
        viewModel.ErrorMessage = result.Success ? null : result.Error;
    }

    private async void OnExportDocx(object? sender, RoutedEventArgs e)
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

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Exportar capítulo (.docx)",
            DefaultExtension = "docx",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("Word") { Patterns = new[] { "*.docx" } }
            }
        });

        var path = file?.TryGetLocalPath();
        if (path is null)
        {
            return;
        }

        var result = viewModel.ExportDocx(path);
        viewModel.ErrorMessage = result.Success ? null : result.Error;
    }
}
