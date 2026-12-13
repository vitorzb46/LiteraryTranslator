using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using LiteraryTranslator.Core.Services;
using LiteraryTranslator.Services;
using LiteraryTranslator.ViewModels;

namespace LiteraryTranslator.Views;

public partial class EditorView : UserControl
{
    private EditorViewModel? _searchBound;

    public EditorView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => BindSearch();
        AddHandler(KeyDownEvent, OnPreviewKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not EditorViewModel viewModel)
        {
            return;
        }

        if (e.Source is ComboBox)
        {
            // Alt+Down belongs to the ComboBox; do not steal it for segment navigation.
            return;
        }

        if (e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            switch (e.Key)
            {
                case Key.Down when viewModel.NextSegmentCommand.CanExecute(null):
                    e.Handled = true;
                    viewModel.NextSegmentCommand.Execute(null);
                    break;
                case Key.Up when viewModel.PreviousSegmentCommand.CanExecute(null):
                    e.Handled = true;
                    viewModel.PreviousSegmentCommand.Execute(null);
                    break;
            }

            return;
        }

        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            return;
        }

        if (e.Key is Key.Up or Key.Down)
        {
            e.Handled = true;
            if (e.Key == Key.Up)
            {
                viewModel.PreviousStatusCommand.Execute(null);
            }
            else
            {
                viewModel.NextStatusCommand.Execute(null);
            }

            return;
        }

        if (ReferenceEquals(e.Source, TargetBox) &&
            GlossaryShortcutIndex(e.Key) is { } glossaryIndex)
        {
            var selectionStart = Math.Min(TargetBox.SelectionStart, TargetBox.SelectionEnd);
            var selectionLength = Math.Abs(TargetBox.SelectionEnd - TargetBox.SelectionStart);
            var caret = viewModel.InsertGlossaryTerm(
                glossaryIndex,
                selectionStart,
                selectionLength);
            if (caret is { } position)
            {
                e.Handled = true;
                TargetBox.CaretIndex = position;
                TargetBox.SelectionStart = position;
                TargetBox.SelectionEnd = position;
            }

            return;
        }

        switch (e.Key)
        {
            case Key.S:
                e.Handled = true;
                viewModel.FlushNow();
                break;
            case Key.Enter:
                e.Handled = true;
                if (viewModel.TranslateCommand.CanExecute(null))
                {
                    viewModel.TranslateCommand.Execute(null);
                }

                break;
            case Key.K:
                e.Handled = true;
                if (viewModel.RunChapterQaCommand.CanExecute(null))
                {
                    viewModel.RunChapterQaCommand.Execute(null);
                }

                break;
        }
    }

    private static int? GlossaryShortcutIndex(Key key) => key switch
    {
        Key.D1 or Key.NumPad1 => 0,
        Key.D2 or Key.NumPad2 => 1,
        Key.D3 or Key.NumPad3 => 2,
        Key.D4 or Key.NumPad4 => 3,
        Key.D5 or Key.NumPad5 => 4,
        Key.D6 or Key.NumPad6 => 5,
        Key.D7 or Key.NumPad7 => 6,
        Key.D8 or Key.NumPad8 => 7,
        Key.D9 or Key.NumPad9 => 8,
        _ => null
    };

    private void BindSearch()
    {
        if (_searchBound is not null)
        {
            _searchBound.SearchHitActivated -= OnSearchHitActivated;
        }

        _searchBound = DataContext as EditorViewModel;
        if (_searchBound is not null)
        {
            _searchBound.SearchHitActivated += OnSearchHitActivated;
        }
    }

    private void OnSearchHitActivated(SearchHit hit)
    {
        var box = hit.Field == SearchService.Original ? SourceBox : TargetBox;
        box.Focus();
        box.SelectionStart = hit.MatchIndex;
        box.SelectionEnd = hit.MatchIndex + hit.MatchLength;
        box.CaretIndex = hit.MatchIndex + hit.MatchLength;
        SearchButton.Flyout?.Hide();
    }

    private static string? _lastClipboardText;
    private static DateTimeOffset _lastClipboardAt;

    private async void OnSearchFlyoutOpened(object? sender, EventArgs e)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() => SearchBox?.Focus());
        await PrefillSearchFromClipboardAsync();
    }

    private async Task PrefillSearchFromClipboardAsync()
    {
        if (DataContext is not EditorViewModel viewModel)
        {
            return;
        }

        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null)
        {
            return;
        }

        string? text;
        try
        {
            text = await clipboard.TryGetTextAsync();
        }
        catch
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var now = DateTimeOffset.Now;
        if (text != _lastClipboardText)
        {
            _lastClipboardText = text;
            _lastClipboardAt = now;
        }

        if (!ClipboardSearchPrefill.ShouldPrefill(text, _lastClipboardAt, now))
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(viewModel.SearchText))
        {
            return;
        }

        viewModel.SearchText = text.Trim();
        SearchBox?.SelectAll();
    }

    private void OpenSearch()
    {
        if (DataContext is not EditorViewModel { HasSegments: true })
        {
            return;
        }

        SearchButton.Flyout?.ShowAt(SearchButton);
        Avalonia.Threading.Dispatcher.UIThread.Post(() => SearchBox?.Focus());
    }

    private void OnReplaceFlyoutOpened(object? sender, EventArgs e)
        => Avalonia.Threading.Dispatcher.UIThread.Post(() => ReplaceFindBox?.Focus());

    private void OpenReplace()
    {
        if (DataContext is not EditorViewModel { HasSegments: true })
        {
            return;
        }

        ReplaceButton.Flyout?.ShowAt(ReplaceButton);
        Avalonia.Threading.Dispatcher.UIThread.Post(() => ReplaceFindBox?.Focus());
    }

    /// <summary>Chapter commands live in the overflow menu; the shortcuts keep them one key away.</summary>
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not EditorViewModel viewModel)
        {
            return;
        }

        if (e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            switch (e.Key)
            {
                case Key.Down:
                    e.Handled = true;
                    viewModel.NextSegmentCommand.Execute(null);
                    break;
                case Key.Up:
                    e.Handled = true;
                    viewModel.PreviousSegmentCommand.Execute(null);
                    break;
            }

            return;
        }

        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            return;
        }

        switch (e.Key)
        {
            case Key.O:
                e.Handled = true;
                OnImportClick(sender, new RoutedEventArgs());
                break;
            case Key.E when e.KeyModifiers.HasFlag(KeyModifiers.Shift):
                e.Handled = true;
                OnExportDocx(sender, new RoutedEventArgs());
                break;
            case Key.E:
                e.Handled = true;
                OnExportTxt(sender, new RoutedEventArgs());
                break;
            case Key.F:
                e.Handled = true;
                OpenSearch();
                break;
            case Key.H:
                e.Handled = true;
                OpenReplace();
                break;
            case Key.S:
                e.Handled = true;
                viewModel.FlushNow();
                break;
            case Key.Enter:
                e.Handled = true;
                viewModel.TranslateCommand.Execute(null);
                break;
            case Key.K:
                e.Handled = true;
                viewModel.RunChapterQaCommand.Execute(null);
                break;
        }
    }

    private async void OnProjectPreferences(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not EditorViewModel viewModel)
        {
            return;
        }

        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null)
        {
            return;
        }

        var window = new ProjectPreferencesWindow { DataContext = viewModel };
        await window.ShowDialog(owner);
    }

    private async void OnManageGlossary(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not EditorViewModel viewModel)
        {
            return;
        }

        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null)
        {
            return;
        }

        var window = new GlossaryWindow(viewModel.Shell.Glossary, viewModel.ProjectId);
        await window.ShowDialog(owner);
        viewModel.ReloadGlossary();
    }

    private void OnSpellMenuOpening(object? sender, CancelEventArgs e)
    {
        if (sender is not ContextMenu menu || DataContext is not EditorViewModel viewModel)
        {
            return;
        }

        menu.Items.Clear();
        var error = TargetBox.ErrorAtCaret;
        if (error is not null)
        {
            var suggestions = viewModel.SuggestSpelling(error.Word);
            if (suggestions.Count == 0)
            {
                menu.Items.Add(new MenuItem { Header = "Sem sugestões", IsEnabled = false });
            }
            else
            {
                foreach (var suggestion in suggestions)
                {
                    var item = new MenuItem { Header = suggestion };
                    item.Click += (_, _) => TargetBox.ReplaceWord(error, suggestion);
                    menu.Items.Add(item);
                }
            }

            menu.Items.Add(new Separator());
            var add = new MenuItem { Header = "Adicionar ao dicionário" };
            add.Click += (_, _) => viewModel.AddSpellingWord(error.Word);
            menu.Items.Add(add);
            menu.Items.Add(new Separator());
        }

        var cut = new MenuItem { Header = "Recortar" };
        cut.Click += (_, _) => TargetBox.Cut();
        var copy = new MenuItem { Header = "Copiar" };
        copy.Click += (_, _) => TargetBox.Copy();
        var paste = new MenuItem { Header = "Colar" };
        paste.Click += (_, _) => TargetBox.Paste();
        menu.Items.Add(cut);
        menu.Items.Add(copy);
        menu.Items.Add(paste);

        menu.Items.Add(new Separator());
        var addTerm = new MenuItem { Header = "Adicionar termo…" };
        addTerm.Click += (_, _) => OpenGlossaryForNewTerm(null, InlineTags.Strip(TargetBox.SelectedText));
        menu.Items.Add(addTerm);
    }

    private void OnCopySource(object? sender, RoutedEventArgs e) => SourceBox.Copy();

    private void OnAddGlossaryTermFromSource(object? sender, RoutedEventArgs e)
        => OpenGlossaryForNewTerm(InlineTags.Strip(SourceBox.SelectedText), null);

    private async void OpenGlossaryForNewTerm(string? source, string? target)
    {
        if (DataContext is not EditorViewModel viewModel)
        {
            return;
        }

        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null)
        {
            return;
        }

        var window = new GlossaryWindow(viewModel.Shell.Glossary, viewModel.ProjectId, source, target);
        await window.ShowDialog(owner);
        viewModel.ReloadGlossary();
    }

    private void OnEditSuggestion(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not EditorViewModel viewModel)
        {
            return;
        }

        viewModel.EditarSugestaoCommand.Execute(null);
        TargetBox.Focus();
    }

    private void OnBold(object? sender, RoutedEventArgs e) => Wrap("b");

    private void OnItalic(object? sender, RoutedEventArgs e) => Wrap("i");

    private void OnUnderline(object? sender, RoutedEventArgs e) => Wrap("u");

    private void Wrap(string tag)
    {
        if (DataContext is not EditorViewModel viewModel)
        {
            return;
        }

        // The selection can be reversed (dragged right-to-left), so normalize it before wrapping.
        var start = Math.Min(TargetBox.SelectionStart, TargetBox.SelectionEnd);
        var length = Math.Abs(TargetBox.SelectionEnd - TargetBox.SelectionStart);
        var caret = viewModel.WrapSelection(tag, start, length);

        TargetBox.Focus();
        TargetBox.CaretIndex = Math.Clamp(caret, 0, TargetBox.Text?.Length ?? 0);
    }

    private void OnExportBilingual(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not EditorViewModel viewModel)
        {
            return;
        }

        if (TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        viewModel.ResetBilingualExportState();
        var window = new BilingualExportWindow { DataContext = viewModel };
        _ = window.ShowDialog(owner);
    }

    private void OnBackupMigration(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not EditorViewModel viewModel)
        {
            return;
        }

        var window = new BackupWindow { DataContext = new BackupViewModel(viewModel.Shell, viewModel.Project) };
        if (TopLevel.GetTopLevel(this) is Window owner)
        {
            _ = window.ShowDialog(owner);
        }
        else
        {
            window.Show();
        }
    }

    private async void OnImportClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not EditorViewModel viewModel || viewModel.IsBusy)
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

    private async void OnImportResources(object? sender, RoutedEventArgs e)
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
            Title = "Importar dicionário/TM",
            AllowMultiple = true,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("TMX/TBX") { Patterns = new[] { "*.tmx", "*.tbx" } }
            }
        });

        var paths = files
            .Select(file => file.TryGetLocalPath())
            .Where(path => path is not null)
            .Select(path => path!)
            .ToList();

        var result = viewModel.ImportResources(paths);
        viewModel.ErrorMessage = result.Success ? null : result.Error;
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
