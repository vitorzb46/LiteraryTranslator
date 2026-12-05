using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;

namespace LiteraryTranslator.ViewModels;

public sealed record StatusOption(SegmentStatus Value, string Label);

public sealed record ThresholdOption(double Value, string Label);

public sealed record SegmentationOption(SegmentationMode Mode, string Label);

public partial class EditorViewModel : ObservableObject, IDisposable
{
    // AD-009 default; the per-project value comes from projects.tm_threshold (AD-017) and is edited in the ⚙ flyout.

    private readonly MainWindowViewModel _shell;
    private readonly Project _project;
    private readonly UndoStack _undo = new();
    private readonly AutosaveCoordinator _autosave;
    private List<Segment> _segments = new();
    private IReadOnlyList<GlossaryEntry> _glossary = Array.Empty<GlossaryEntry>();
    private int _currentIndex;
    private bool _suppress;

    [ObservableProperty]
    private string _projectName = string.Empty;

    [ObservableProperty]
    private Chapter? _selectedChapter;

    [ObservableProperty]
    private string _sourceText = string.Empty;

    [ObservableProperty]
    private string _targetText = string.Empty;

    [ObservableProperty]
    private string _saveState = string.Empty;

    [ObservableProperty]
    private StatusOption? _selectedStatusOption;

    [ObservableProperty]
    private SegmentRowViewModel? _selectedRow;

    [ObservableProperty]
    private int _currentSegmentNumber;

    [ObservableProperty]
    private int _segmentCount;

    [ObservableProperty]
    private int _progressPercent;

    [ObservableProperty]
    private string _segmentLabel = "0 / 0";

    [ObservableProperty]
    private string _segmentCounter = "0 de 0";

    [ObservableProperty]
    private string _progressLabel = "Progresso: 0%";

    [ObservableProperty]
    private bool _hasTmSuggestions;

    [ObservableProperty]
    private bool _hasGlossaryHits;

    [ObservableProperty]
    private bool _hasQaIssues;

    [ObservableProperty]
    private bool _hasChapterQa;

    [ObservableProperty]
    private string _chapterQaSummary = "QA do capítulo ainda não executado";

    [ObservableProperty]
    private string _qaSummary = "sem avisos";

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private bool _hasError;

    [ObservableProperty]
    private bool _hasSegments;

    [ObservableProperty]
    private int _debounceMs;

    [ObservableProperty]
    private ThresholdOption? _selectedThresholdOption;

    [ObservableProperty]
    private ThresholdOption? _selectedGlossaryThresholdOption;

    [ObservableProperty]
    private SegmentationOption? _selectedSegmentationOption;

    public EditorViewModel(MainWindowViewModel shell, Project project)
    {
        _shell = shell;
        _project = project;
        ProjectName = project.Name;

        _debounceMs = project.AutoSaveDebounceMs;
        _selectedThresholdOption = TmThresholdOptions.FirstOrDefault(option => Math.Abs(option.Value - project.TmThreshold) < 0.001)
            ?? TmThresholdOptions.First(option => Math.Abs(option.Value - ProjectSettingsService.DefaultTmThreshold) < 0.001);
        _selectedSegmentationOption = SegmentationOptions.First(option => option.Mode == project.Segmentation);
        _selectedGlossaryThresholdOption = GlossaryThresholdOptions.FirstOrDefault(option => Math.Abs(option.Value - project.GlossaryThreshold) < 0.001)
            ?? GlossaryThresholdOptions.First(option => Math.Abs(option.Value - ProjectSettingsService.DefaultGlossaryThreshold) < 0.001);
        _autosave = new AutosaveCoordinator(project.AutoSaveDebounceMs, new ThreadingTimerAutosaveTimer());
        _autosave.StateChanged += (_, state) => SetSaveState(state);

        _glossary = shell.Glossary.GetByProject(project.Id);
        SaveState = "Salvo";
        ReloadChapters();
    }

    public ObservableCollection<Chapter> Chapters { get; } = new();

    public ObservableCollection<SegmentRowViewModel> SegmentRows { get; } = new();

    public ObservableCollection<TmSuggestionViewModel> TmSuggestions { get; } = new();

    public ObservableCollection<GlossaryHitViewModel> GlossaryHits { get; } = new();

    public ObservableCollection<QaIssueViewModel> QaIssues { get; } = new();

    public ObservableCollection<ChapterQaGroupViewModel> ChapterQaGroups { get; } = new();

    public IReadOnlyList<int> DebounceOptions { get; } = new[] { 500, 1000, 1500, 2000 };

    public IReadOnlyList<SegmentationOption> SegmentationOptions { get; } = new[]
    {
        new SegmentationOption(SegmentationMode.Paragraphs, "Parágrafos"),
        new SegmentationOption(SegmentationMode.Sentences, "Sentenças")
    };

    public IReadOnlyList<ThresholdOption> GlossaryThresholdOptions { get; } = new[]
    {
        new ThresholdOption(0.80, "80%"),
        new ThresholdOption(0.85, "85%"),
        new ThresholdOption(0.90, "90%")
    };

    public IReadOnlyList<ThresholdOption> TmThresholdOptions { get; } = new[]
    {
        new ThresholdOption(0.30, "30%"),
        new ThresholdOption(0.50, "50%"),
        new ThresholdOption(0.60, "60%"),
        new ThresholdOption(0.70, "70%"),
        new ThresholdOption(0.80, "80%"),
        new ThresholdOption(0.90, "90%"),
        new ThresholdOption(1.00, "100%")
    };

    public double ProgressValue => ProgressPercent;

    public IReadOnlyList<StatusOption> StatusOptions { get; } = new[]
    {
        new StatusOption(SegmentStatus.Empty, "Vazio"),
        new StatusOption(SegmentStatus.Draft, "Rascunho"),
        new StatusOption(SegmentStatus.Translated, "Traduzido"),
        new StatusOption(SegmentStatus.NeedsReview, "Revisar"),
        new StatusOption(SegmentStatus.Approved, "Aprovado")
    };

    public void ReloadChapters()
    {
        Chapters.Clear();
        foreach (var chapter in _shell.Chapters.GetByProject(_project.Id))
        {
            Chapters.Add(chapter);
        }

        if (Chapters.Count > 0)
        {
            _suppress = true;
            SelectedChapter = Chapters[0];
            _suppress = false;
            LoadChapter(Chapters[0]);
        }
        else
        {
            ClearEditor();
        }
    }

    public void ImportChapter(string title, string text)
    {
        FlushNow();
        var service = new ChapterImportService(_shell.Chapters, _shell.Segments);
        var chapter = service.Import(_project.Id, title, text, _project.Segmentation);
        ErrorMessage = null;

        Chapters.Clear();
        foreach (var existing in _shell.Chapters.GetByProject(_project.Id))
        {
            Chapters.Add(existing);
        }

        var selected = Chapters.FirstOrDefault(c => c.Id == chapter.Id) ?? Chapters[0];
        _suppress = true;
        SelectedChapter = selected;
        _suppress = false;
        LoadChapter(selected);
    }

    /// <summary>S3-10: imports a TMX/TBX into the open project's dictionary/TM.</summary>
    public ResourceImportResult ImportResources(string path)
    {
        var importer = new ResourceImportService(_shell.Glossary, _shell.TranslationMemory);
        var result = importer.ImportAuto(_project.Id, path, _project.SourceLanguage, _project.TargetLanguage);
        if (result.Success)
        {
            ReloadGlossary();
            RefreshTm();
        }

        return result;
    }

    public void FlushNow() => _autosave.FlushOnce();

    public void Dispose() => _autosave.Dispose();

    /// <summary>Wraps (or toggles off) the current selection in an inline tag (AD-001) and returns the caret.</summary>
    public MainWindowViewModel Shell => _shell;

    public long ProjectId => _project.Id;

    /// <summary>Called after the glossary manager closes so the panel reflects the new terms.</summary>
    public void ReloadGlossary()
    {
        _glossary = _shell.Glossary.GetByProject(_project.Id);
        RefreshGlossary();
        RefreshQa();
    }

    public ExportResult ExportTxt(string path) => TxtExporter.Export(_segments, path);

    public ExportResult ExportDocx(string path) => DocxExporter.Export(_segments, path);

    public int WrapSelection(string tag, int selectionStart, int selectionLength)
    {
        if (_segments.Count == 0)
        {
            return selectionStart;
        }

        var result = InlineTags.Wrap(TargetText, selectionStart, selectionLength, tag);
        TargetText = result.Text;
        return result.Caret;
    }

    partial void OnSelectedChapterChanged(Chapter? value)
    {
        if (_suppress || value is null)
        {
            return;
        }

        LoadChapter(value);
    }

    partial void OnSelectedRowChanged(SegmentRowViewModel? value)
    {
        if (_suppress || value is null || _segments.Count == 0)
        {
            return;
        }

        var index = value.Number - 1;
        if (index == _currentIndex || index < 0 || index >= _segments.Count)
        {
            return;
        }

        FlushNow();
        _currentIndex = index;
        LoadCurrent();
    }

    partial void OnTargetTextChanged(string value)
    {
        if (_suppress || _segments.Count == 0)
        {
            return;
        }

        var segment = _segments[_currentIndex];
        segment.Target = value;
        segment.Status = SegmentEditing.StatusForText(value, segment.Status);

        SyncStatusOption(segment.Status);
        SyncCurrentRow(segment);
        _undo.Record(value, DateTimeOffset.UtcNow);
        ScheduleSave();
        UpdateProgress();
        RefreshQa();
    }

    partial void OnSelectedSegmentationOptionChanged(SegmentationOption? value)
    {
        if (_suppress || value is null)
        {
            return;
        }

        _project.Segmentation = value.Mode;
        _shell.Projects.UpdateSegmentation(_project.Id, value.Mode);
    }

    partial void OnSelectedThresholdOptionChanged(ThresholdOption? value)
    {
        if (_suppress || value is null)
        {
            return;
        }

        if (!new ProjectSettingsService(_shell.Projects).TrySetThreshold(_project.Id, value.Value))
        {
            ErrorMessage = "O threshold da TM deve estar entre 30% e 100%.";
            return;
        }

        _project.TmThreshold = value.Value;
        ErrorMessage = null;
        RefreshTm();
    }

    partial void OnSelectedGlossaryThresholdOptionChanged(ThresholdOption? value)
    {
        if (_suppress || value is null)
        {
            return;
        }

        if (!new ProjectSettingsService(_shell.Projects).TrySetGlossaryThreshold(_project.Id, value.Value))
        {
            ErrorMessage = "O threshold do dicionário deve estar entre 80% e 90%.";
            return;
        }

        _project.GlossaryThreshold = value.Value;
        ErrorMessage = null;
        RefreshGlossary();
        RefreshQa();
    }

    partial void OnSelectedStatusOptionChanged(StatusOption? value)
    {
        if (_suppress || value is null || _segments.Count == 0)
        {
            return;
        }

        var segment = _segments[_currentIndex];
        segment.Status = value.Value;
        SyncCurrentRow(segment);
        ScheduleSave();
        UpdateProgress();
        RefreshQa();
    }

    partial void OnProgressPercentChanged(int value) => OnPropertyChanged(nameof(ProgressValue));

    partial void OnErrorMessageChanged(string? value) => HasError = !string.IsNullOrEmpty(value);

    partial void OnDebounceMsChanged(int value)
    {
        if (_suppress)
        {
            return;
        }

        if (!AutosaveSettings.IsValidDebounce(value))
        {
            _suppress = true;
            DebounceMs = _project.AutoSaveDebounceMs;
            _suppress = false;
            ErrorMessage = $"O debounce deve estar entre {AutosaveSettings.MinDebounceMs} e {AutosaveSettings.MaxDebounceMs} ms.";
            return;
        }

        var settings = new ProjectSettingsService(_shell.Projects);
        settings.TrySetDebounce(_project.Id, value, _project.Theme);
        _project.AutoSaveDebounceMs = value;
        _autosave.UpdateDebounce(TimeSpan.FromMilliseconds(value));
        ErrorMessage = null;
    }

    [RelayCommand]
    private async Task NextSegmentAsync() => await MoveAsync(1);

    [RelayCommand]
    private async Task PreviousSegmentAsync() => await MoveAsync(-1);

    [RelayCommand]
    private void Undo()
    {
        var text = _undo.Undo();
        if (text is not null)
        {
            ApplyHistory(text);
        }
    }

    [RelayCommand]
    private void Redo()
    {
        var text = _undo.Redo();
        if (text is not null)
        {
            ApplyHistory(text);
        }
    }

    private async Task MoveAsync(int delta)
    {
        if (_segments.Count == 0)
        {
            return;
        }

        await _autosave.FlushAsync();

        var next = _currentIndex + delta;
        if (next < 0 || next >= _segments.Count)
        {
            return;
        }

        _currentIndex = next;
        LoadCurrent();
    }

    private void LoadChapter(Chapter chapter)
    {
        // Criterion 25/26/28: never drop a pending write when the chapter changes.
        FlushNow();
        _segments = _shell.Segments.GetByChapter(chapter.Id).ToList();
        ClearChapterQa();
        _currentIndex = 0;
        HasSegments = _segments.Count > 0;
        ErrorMessage = null;

        RebuildSegmentRows();

        if (_segments.Count > 0)
        {
            LoadCurrent();
        }
        else
        {
            ClearEditor();
        }

        UpdateProgress();
    }

    private void RebuildSegmentRows()
    {
        SegmentRows.Clear();
        for (var i = 0; i < _segments.Count; i++)
        {
            SegmentRows.Add(new SegmentRowViewModel(_segments[i], i + 1));
        }
    }

    private void LoadCurrent()
    {
        var segment = _segments[_currentIndex];
        _suppress = true;
        SourceText = segment.Source;
        TargetText = segment.Target;
        SelectedStatusOption = StatusOptions.First(option => option.Value == segment.Status);
        SelectedRow = SegmentRows.Count > _currentIndex ? SegmentRows[_currentIndex] : null;
        _suppress = false;

        _undo.Reset(segment.Target);
        CurrentSegmentNumber = _currentIndex + 1;
        UpdateProgress();
        RefreshTm();
        RefreshGlossary();
        RefreshQa();
    }

    private void RefreshTm()
    {
        TmSuggestions.Clear();
        if (_segments.Count == 0)
        {
            HasTmSuggestions = false;
            return;
        }

        var candidates = _shell.TranslationMemory.Search(
            _project.Id,
            _segments[_currentIndex].Source,
            _project.TmThreshold);

        foreach (var candidate in candidates)
        {
            TmSuggestions.Add(new TmSuggestionViewModel(candidate, ApplySuggestion));
        }

        HasTmSuggestions = TmSuggestions.Count > 0;
    }

    private void RefreshGlossary()
    {
        GlossaryHits.Clear();
        if (_segments.Count == 0)
        {
            HasGlossaryHits = false;
            return;
        }

        foreach (var match in GlossaryMatcher.Find(_glossary, _segments[_currentIndex].Source, _project.GlossaryThreshold))
        {
            GlossaryHits.Add(new GlossaryHitViewModel(match));
        }

        HasGlossaryHits = GlossaryHits.Count > 0;
    }

    private void RefreshQa()
    {
        QaIssues.Clear();
        if (_segments.Count == 0)
        {
            HasQaIssues = false;
            QaSummary = "sem avisos";
            return;
        }

        var segment = _segments[_currentIndex];
        var issues = SegmentQa.Check(segment, _glossary, _project.GlossaryThreshold);
        foreach (var issue in issues)
        {
            QaIssues.Add(new QaIssueViewModel(issue, CurrentSegmentNumber, () => GoToSegment(CurrentSegmentNumber)));
        }

        HasQaIssues = QaIssues.Count > 0;
        QaSummary = issues.Count switch
        {
            0 => "sem avisos",
            1 => "1 aviso",
            _ => $"{issues.Count} avisos"
        };
    }

    [RelayCommand]
    private void RunChapterQa()
    {
        ChapterQaGroups.Clear();
        var groups = SegmentQa.CheckChapter(_segments, _glossary, _project.GlossaryThreshold);
        foreach (var group in groups)
        {
            ChapterQaGroups.Add(new ChapterQaGroupViewModel(group, GoToSegment));
        }

        HasChapterQa = groups.Count > 0;
        var total = groups.Sum(group => group.Findings.Count);
        ChapterQaSummary = groups.Count == 0
            ? "sem avisos no capítulo"
            : $"{total} aviso(s) em {groups.Count} categoria(s)";
    }

    private void ClearChapterQa()
    {
        ChapterQaGroups.Clear();
        HasChapterQa = false;
        ChapterQaSummary = "QA do capítulo ainda não executado";
    }

    private void ApplySuggestion(string target)
    {
        if (_segments.Count == 0)
        {
            return;
        }

        TargetText = target;
    }

    private void GoToSegment(int number)
    {
        var index = number - 1;
        if (index < 0 || index >= _segments.Count || index == _currentIndex)
        {
            return;
        }

        FlushNow();
        _currentIndex = index;
        LoadCurrent();
    }

    private void SyncCurrentRow(Segment segment)
    {
        if (_currentIndex < SegmentRows.Count)
        {
            SegmentRows[_currentIndex].Sync(segment.Target, segment.Status);
        }
    }

    private void ApplyHistory(string text)
    {
        if (_segments.Count == 0)
        {
            return;
        }

        _suppress = true;
        TargetText = text;
        _suppress = false;

        var segment = _segments[_currentIndex];
        segment.Target = text;
        segment.Status = SegmentEditing.StatusForText(text, segment.Status);

        SyncStatusOption(segment.Status);
        SyncCurrentRow(segment);
        ScheduleSave();
        UpdateProgress();
        RefreshQa();
    }

    private void ScheduleSave()
    {
        if (_segments.Count == 0)
        {
            return;
        }

        var segment = _segments[_currentIndex];
        var id = segment.Id;
        var target = segment.Target;
        var status = segment.Status;

        _autosave.Schedule(() =>
        {
            _shell.Segments.UpdateTarget(id, target, status);
            return Task.CompletedTask;
        });
    }

    private void SyncStatusOption(SegmentStatus status)
    {
        var option = StatusOptions.FirstOrDefault(candidate => candidate.Value == status);
        if (option is null || ReferenceEquals(option, SelectedStatusOption))
        {
            return;
        }

        _suppress = true;
        SelectedStatusOption = option;
        _suppress = false;
    }

    private void UpdateProgress()
    {
        ProgressPercent = ProgressCalculator.PercentTranslated(_segments);
        SegmentCount = _segments.Count;
        CurrentSegmentNumber = _segments.Count == 0 ? 0 : _currentIndex + 1;
        SegmentLabel = $"{CurrentSegmentNumber} / {SegmentCount}";
        SegmentCounter = $"{CurrentSegmentNumber} de {SegmentCount}";
        ProgressLabel = $"Progresso: {ProgressPercent}%";
    }

    private void ClearEditor()
    {
        _segments = new List<Segment>();
        SegmentRows.Clear();
        TmSuggestions.Clear();
        GlossaryHits.Clear();
        QaIssues.Clear();
        HasTmSuggestions = false;
        HasGlossaryHits = false;
        HasQaIssues = false;
        QaSummary = "sem avisos";
        ClearChapterQa();

        _suppress = true;
        SourceText = string.Empty;
        TargetText = string.Empty;
        SelectedStatusOption = StatusOptions[0];
        SelectedRow = null;
        _suppress = false;

        HasSegments = false;
        CurrentSegmentNumber = 0;
        UpdateProgress();
    }

    private void SetSaveState(AutosaveState state)
    {
        var label = state switch
        {
            AutosaveState.Saving => "Salvando…",
            AutosaveState.Saved => "Salvo",
            AutosaveState.Error => "Erro ao salvar",
            _ => string.Empty
        };

        if (Dispatcher.UIThread.CheckAccess())
        {
            SaveState = label;
        }
        else
        {
            Dispatcher.UIThread.Post(() => SaveState = label);
        }
    }
}
