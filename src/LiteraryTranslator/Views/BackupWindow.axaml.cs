using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using LiteraryTranslator.ViewModels;

namespace LiteraryTranslator.Views;

public partial class BackupWindow : Window
{
    public BackupWindow() => InitializeComponent();

    private BackupViewModel? ViewModel => DataContext as BackupViewModel;

    private async void OnChooseDirectory(object? sender, RoutedEventArgs e)
    {
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Pasta de backup",
                AllowMultiple = false
            });

            if (folders.Count > 0 && folders[0].TryGetLocalPath() is { } path)
            {
                ViewModel?.SetDirectory(path);
            }
        }
        catch (Exception exception)
        {
            ViewModel?.Fail(exception.Message);
        }
    }

    private void OnManualBackup(object? sender, RoutedEventArgs e) => ViewModel?.ManualBackup();

    private async void OnRestore(object? sender, RoutedEventArgs e)
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Restaurar backup",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("Banco de backup") { Patterns = new[] { "*.db" } }
                }
            });

            if (files.Count > 0 && files[0].TryGetLocalPath() is { } path && ViewModel?.RestoreFrom(path) == true)
            {
                Complete();
            }
        }
        catch (Exception exception)
        {
            ViewModel?.Fail(exception.Message);
        }
    }

    private async void OnExport(object? sender, RoutedEventArgs e)
    {
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Exportar .ltrproj",
                SuggestedFileName = SuggestedName(),
                DefaultExtension = "ltrproj",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("Projeto LiteraryTranslator") { Patterns = new[] { "*.ltrproj" } }
                }
            });

            if (file?.TryGetLocalPath() is { } path)
            {
                ViewModel?.ExportLtrProjTo(path);
            }
        }
        catch (Exception exception)
        {
            ViewModel?.Fail(exception.Message);
        }
    }

    private async void OnImport(object? sender, RoutedEventArgs e)
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Importar .ltrproj",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("Projeto LiteraryTranslator") { Patterns = new[] { "*.ltrproj" } }
                }
            });

            if (files.Count > 0 && files[0].TryGetLocalPath() is { } path && ViewModel?.ImportLtrProjFrom(path) == true)
            {
                Complete();
            }
        }
        catch (Exception exception)
        {
            ViewModel?.Fail(exception.Message);
        }
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();

    private string SuggestedName()
    {
        var name = ViewModel?.Project.Name ?? "projeto";
        var safe = string.Concat(name.Where(character => !Path.GetInvalidFileNameChars().Contains(character)));
        return safe + ".ltrproj";
    }

    private void Complete()
    {
        ViewModel?.Shell.ShowProjects();
        Close();
    }
}
