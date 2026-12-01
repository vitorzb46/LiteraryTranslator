using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.ViewModels;

namespace LiteraryTranslator.Views;

public partial class NewProjectWindow : Window
{
    private sealed record ReuseTarget(long Id, string Name);

    public NewProjectWindow() : this(Array.Empty<Project>())
    {
    }

    public NewProjectWindow(IReadOnlyList<Project> otherProjects)
    {
        InitializeComponent();

        var targets = new List<ReuseTarget> { new(0, "Nenhum") };
        targets.AddRange(otherProjects.Select(project => new ReuseTarget(project.Id, project.Name)));
        ReuseCombo.ItemsSource = targets;
        ReuseCombo.SelectedIndex = 0;
    }

    private async void OnChooseImport(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Importar dicionário/TM",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("TMX/TBX") { Patterns = new[] { "*.tmx", "*.tbx" } }
            }
        });

        if (files.Count > 0)
        {
            ImportPathBox.Text = files[0].TryGetLocalPath() ?? string.Empty;
        }
    }

    private void OnCreate(object? sender, RoutedEventArgs e)
    {
        var name = NameBox.Text?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            ErrorText.Text = "O nome do projeto é obrigatório";
            ErrorText.IsVisible = true;
            return;
        }

        var segmentation = SegmentationBox.SelectedIndex == 1
            ? SegmentationMode.Sentences
            : SegmentationMode.Paragraphs;

        long? reuseFrom = null;
        if (ReuseCombo.SelectedItem is ReuseTarget { Id: > 0 } target)
        {
            reuseFrom = target.Id;
        }

        var importPath = string.IsNullOrWhiteSpace(ImportPathBox.Text) ? null : ImportPathBox.Text!.Trim();

        Close(new NewProjectResult(
            name,
            SourceLangBox.Text?.Trim() ?? string.Empty,
            TargetLangBox.Text?.Trim() ?? string.Empty,
            segmentation,
            ContextBox.Text?.Trim() ?? string.Empty,
            reuseFrom,
            importPath));
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}
