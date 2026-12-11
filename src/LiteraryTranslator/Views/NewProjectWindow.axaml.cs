using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using LiteraryTranslator.ViewModels;

namespace LiteraryTranslator.Views;

public partial class NewProjectWindow : Window
{
    private sealed record ReuseTarget(long Id, string Name);

    private readonly IReadOnlyList<Project> _otherProjects;
    private readonly DictionaryInstaller? _dictionaries;
    private readonly List<string> _importFiles = new();

    public NewProjectWindow() : this(Array.Empty<Project>(), null)
    {
    }

    public NewProjectWindow(
        IReadOnlyList<Project> otherProjects,
        DictionaryInstaller? dictionaries = null)
    {
        _otherProjects = otherProjects;
        _dictionaries = dictionaries;
        InitializeComponent();

        var targets = new List<ReuseTarget> { new(0, "Nenhum") };
        targets.AddRange(otherProjects.Select(project => new ReuseTarget(project.Id, project.Name)));

        foreach (var combo in new[] { ReuseGlossaryCombo, ReuseTmCombo })
        {
            combo.ItemsSource = targets;
            combo.SelectedIndex = 0;
        }

        SourceLanguageBox.ItemsSource = LanguageCatalog.All;
        TargetLanguageBox.ItemsSource = LanguageCatalog.All;
        SourceLanguageBox.SelectedItem = LanguageCatalog.Find("en-US");
        TargetLanguageBox.SelectedItem = LanguageCatalog.Find("pt-BR");
        TargetLanguageBox.SelectionChanged += (_, _) => UpdateTargetDictionaryStatus();
        UpdateTargetDictionaryStatus();
    }

    private void UpdateTargetDictionaryStatus()
    {
        if (TargetLanguageBox.SelectedItem is not LanguageOption target)
        {
            TargetDictionaryStatus.Text = string.Empty;
            return;
        }

        var status = _dictionaries?.GetStatus(target.Tag) ?? DictionaryStatus.Unavailable;
        TargetDictionaryStatus.Text = status switch
        {
            DictionaryStatus.Installed => "Dicionário já instalado.",
            DictionaryStatus.Available => "Dicionário disponível para download.",
            _ => "Sem dicionário para este idioma."
        };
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

        if (SourceLanguageBox.SelectedItem is not LanguageOption source)
        {
            ErrorText.Text = "Selecione o idioma de origem";
            ErrorText.IsVisible = true;
            return;
        }

        if (TargetLanguageBox.SelectedItem is not LanguageOption target)
        {
            ErrorText.Text = "Selecione o idioma de destino";
            ErrorText.IsVisible = true;
            return;
        }

        Close(new NewProjectResult(
            name,
            source.Tag,
            target.Tag,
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
