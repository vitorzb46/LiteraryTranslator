using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.ViewModels;

namespace LiteraryTranslator.Views;

public partial class NewProjectWindow : Window
{
    private sealed record ReuseTarget(long Id, string Name);

    private readonly IReadOnlyList<Project> _otherProjects;
    private readonly List<string> _importFiles = new();

    public NewProjectWindow() : this(Array.Empty<Project>())
    {
    }

    public NewProjectWindow(IReadOnlyList<Project> otherProjects)
    {
        _otherProjects = otherProjects;
        InitializeComponent();

        var targets = new List<ReuseTarget> { new(0, "Nenhum") };
        targets.AddRange(otherProjects.Select(project => new ReuseTarget(project.Id, project.Name)));

        foreach (var combo in new[] { ReuseGlossaryCombo, ReuseTmCombo })
        {
            combo.ItemsSource = targets;
            combo.SelectedIndex = 0;
        }
    }

    private async void OnChooseImport(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Importar dicionário/TM",
            AllowMultiple = true,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("TMX/TBX") { Patterns = new[] { "*.tmx", "*.tbx" } }
            }
        });

        foreach (var file in files)
        {
            var path = file.TryGetLocalPath();
            if (path is not null)
            {
                _importFiles.Add(path);
            }
        }

        ImportFilesText.Text = _importFiles.Count == 0
            ? "Nenhum arquivo"
            : string.Join(", ", _importFiles.Select(Path.GetFileName));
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

        Close(new NewProjectResult(
            name,
            SourceLangBox.Text?.Trim() ?? string.Empty,
            TargetLangBox.Text?.Trim() ?? string.Empty,
            segmentation,
            ContextBox.Text?.Trim() ?? string.Empty,
            SelectedId(ReuseGlossaryCombo),
            SelectedId(ReuseTmCombo),
            _importFiles.ToList()));
    }

    private static long? SelectedId(ComboBox combo)
        => combo.SelectedItem is ReuseTarget { Id: > 0 } target ? target.Id : null;

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}
