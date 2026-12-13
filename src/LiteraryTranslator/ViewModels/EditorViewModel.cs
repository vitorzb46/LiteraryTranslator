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
    private readonly Func<TranslationService>? _translationFactory;
    private readonly Func<GrammarService?>? _grammarFactory;
    private readonly SpellCheckService _spellCheck;
    private long _saveStateVersion;
    private CancellationTokenSource? _translationCts;
    private readonly DispatcherTimer _spellTimer;
    private Chapter? _loadedChapter;
    private readonly UndoStack _undo = new();
    private readonly AutosaveCoordinator _autosave;
    private List<Segment> _segments = new();
    private IReadOnlyList<GlossaryEntry> _glossary = Array.Empty<GlossaryEntry>();
    private IReadOnlyList<GlossaryMatch> _glossaryMatches = Array.Empty<GlossaryMatch>();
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
    private string _tmSearchText = string.Empty;

    [ObservableProperty]
    private bool _hasTmSearchResults;

    [ObservableProperty]
    private bool _hasTmSearch;

    [ObservableProperty]
    private bool _hasTmSearchNoResults;

    [ObservableProperty]
    private string _tmSearchSummary = string.Empty;

    [ObservableProperty]
    private bool _hasGlossaryHits;

    [ObservableProperty]
    private bool _hasQaIssues;

    [ObservableProperty]
    private bool _hasChapterQa;

    [ObservableProperty]
    private string _newNoteText = string.Empty;

    [ObservableProperty]
    private bool _hasNotes;

    [ObservableProperty]
    private int _statsSegments;

    [ObservableProperty]
    private int _statsSourceWords;

    [ObservableProperty]
    private int _statsSourceCharacters;

    [ObservableProperty]
    private int _statsTargetWords;

    [ObservableProperty]
    private int _statsTargetCharacters;

    [ObservableProperty]
    private int _statsPercentTranslated;

    [ObservableProperty]
    private string _selectedBilingualFormat = "HTML";

    [ObservableProperty]
    private string _selectedBilingualLayout = "Lado a lado";

    [ObservableProperty]
    private string _bilingualExportMessage = string.Empty;

    [ObservableProperty]
    private bool _hasBilingualExportMessage;

    [ObservableProperty]
    private bool _hasBilingualExportError;

    public IReadOnlyList<string> BilingualFormats { get; } = new[] { "HTML", "DOCX" };

    public IReadOnlyList<string> BilingualLayouts { get; } = new[] { "Lado a lado", "Intercalado" };

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private bool _hasSearchResults;

    [ObservableProperty]
    private bool _hasSearched;

    [ObservableProperty]
    private string _searchSummary = string.Empty;

    [ObservableProperty]
    private string _replaceFind = string.Empty;

    [ObservableProperty]
    private string _replaceWith = string.Empty;

    [ObservableProperty]
    private string _selectedReplaceScope = "Traduzido";

    [ObservableProperty]
    private string _replaceSummary = string.Empty;

    [ObservableProperty]
    private bool _hasReplaceSummary;

    [ObservableProperty]
    private bool _isReplacePending;

    [ObservableProperty]
    private string _pendingReplaceLabel = string.Empty;

    public IReadOnlyList<string> ReplaceScopes { get; } = new[] { "Traduzido", "Original" };

    private PendingReplace? _pendingReplace;
    private int _replaceCursorSegment;
    private int _replaceCursorIndex;

    private sealed record PendingReplace(int SegmentIndex, bool Source, int MatchIndex, int MatchLength);

    private bool ReplacingSource => SelectedReplaceScope == "Original";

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
    private bool _hasChapter;

    [ObservableProperty]
    private bool _isConfirmingChapterDelete;

    [ObservableProperty]
    private string _chapterDeletePrompt = string.Empty;

    [ObservableProperty]
    private int _debounceMs;

    [ObservableProperty]
    private ThresholdOption? _selectedThresholdOption;

    [ObservableProperty]
    private ThresholdOption? _selectedGlossaryThresholdOption;

    [ObservableProperty]
    private SegmentationOption? _selectedSegmentationOption;

    [ObservableProperty]
    private bool _hasSuggestion;

    [ObservableProperty]
    private string? _pendingSuggestion;

    [ObservableProperty]
    private string _suggestionLabel = string.Empty;

    [ObservableProperty]
    private bool _isMyMemoryHint;

    [ObservableProperty]
    private bool _isOffline;

    [ObservableProperty]
    private bool _isQuotaWarning;

    [ObservableProperty]
    private string _usageText = string.Empty;

    [ObservableProperty]
    private bool _hasUsage;

    [ObservableProperty]
    private string _fixedContext = string.Empty;

    [ObservableProperty]
    private string _currencySymbol = string.Empty;

    [ObservableProperty]
    private bool _showContextView;

    [ObservableProperty]
    private string _contextMode = "Original";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isGrammarBusy;

    [ObservableProperty]
    private string _grammarMessage = string.Empty;

    [ObservableProperty]
    private bool _hasGrammarResult;

    [ObservableProperty]
    private IReadOnlyList<SpellError> _spellErrors = [];

    [ObservableProperty]
    private bool _isSpellDictionaryMissing;

    [ObservableProperty]
    private string _spellDictionaryMessage = string.Empty;

    public EditorViewModel(MainWindowViewModel shell, Project project)
        : this(shell, project, null)
    {
    }

    public EditorViewModel(
        MainWindowViewModel shell,
        Project project,
        Func<TranslationService>? translationFactory,
        Func<GrammarService?>? grammarFactory = null,
        SpellCheckService? spellCheck = null)
    {
        _shell = shell;
        _project = project;
        _translationFactory = translationFactory;
        _grammarFactory = grammarFactory;
        _spellCheck = spellCheck ?? shell.SpellCheck;
        ProjectName = project.Name;
        FixedContext = project.FixedContext;
        CurrencySymbol = project.CurrencySymbol;

        _debounceMs = project.AutoSaveDebounceMs;
        _selectedThresholdOption = TmThresholdOptions.FirstOrDefault(option => Math.Abs(option.Value - project.TmThreshold) < 0.001)
            ?? TmThresholdOptions.First(option => Math.Abs(option.Value - ProjectSettingsService.DefaultTmThreshold) < 0.001);
        _selectedSegmentationOption = SegmentationOptions.First(option => option.Mode == project.Segmentation);
        _selectedGlossaryThresholdOption = GlossaryThresholdOptions.FirstOrDefault(option => Math.Abs(option.Value - project.GlossaryThreshold) < 0.001)
            ?? GlossaryThresholdOptions.First(option => Math.Abs(option.Value - ProjectSettingsService.DefaultGlossaryThreshold) < 0.001);
        _autosave = new AutosaveCoordinator(project.AutoSaveDebounceMs, new ThreadingTimerAutosaveTimer());
        _autosave.StateChanged += (_, state) => SetSaveState(state);

        _glossary = shell.Glossary.GetByProject(project.Id);
        shell.TranslationMemory.BackfillFromProject(project.Id);
        _spellTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _spellTimer.Tick += (_, _) =>
        {
            _spellTimer.Stop();
            RefreshSpelling();
        };
        SaveState = "Salvo";
        ReloadChapters();
        UpdateTranslationHints();
    }

    public ObservableCollection<Chapter> Chapters { get; } = new();

    public ObservableCollection<SegmentRowViewModel> SegmentRows { get; } = new();

    public ObservableCollection<ContextLineViewModel> ContextLines { get; } = new();

    public IReadOnlyList<string> ContextOptions { get; } = new[] { "Original", "Traduzido" };

    public bool ShowOriginalView
    {
        get => !ShowContextView;
        set
        {
            if (value)
            {
                ShowContextView = false;
            }
        }
    }

    public ObservableCollection<TmSuggestionViewModel> TmSuggestions { get; } = new();

    public ObservableCollection<TmSearchHitViewModel> TmSearchResults { get; } = new();

    public ObservableCollection<GlossaryHitViewModel> GlossaryHits { get; } = new();

    public ObservableCollection<QaIssueViewModel> QaIssues { get; } = new();

    public ObservableCollection<ChapterQaGroupViewModel> ChapterQaGroups { get; } = new();

    public ObservableCollection<SegmentNoteViewModel> SegmentNotes { get; } = new();

    public ObservableCollection<SearchHitViewModel> SearchResults { get; } = new();

    public event Action<SearchHit>? SearchHitActivated;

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
            var selected = Chapters.FirstOrDefault(chapter => chapter.Id == _project.LastChapterId)
                           ?? Chapters[0];
            _suppress = true;
            SelectedChapter = selected;
            _suppress = false;
            LoadChapter(selected);
        }
        else
        {
            ClearEditor();
        }
    }

    [RelayCommand]
    private void RequestDeleteChapter()
    {
        if (_loadedChapter is null || IsBusy)
        {
            return;
        }

        ChapterDeletePrompt = $"Excluir o capítulo “{_loadedChapter.Title}” e todos os seus segmentos?";
        IsConfirmingChapterDelete = true;
    }

    [RelayCommand]
    private void CancelDeleteChapter()
    {
        IsConfirmingChapterDelete = false;
        ChapterDeletePrompt = string.Empty;
    }

    [RelayCommand]
    private void ConfirmDeleteChapter()
    {
        if (!IsConfirmingChapterDelete || _loadedChapter is null || IsBusy)
        {
            return;
        }

        var chapter = _loadedChapter;
        var index = Chapters.ToList().FindIndex(item => item.Id == chapter.Id);
        IsConfirmingChapterDelete = false;
        ChapterDeletePrompt = string.Empty;
        FlushNow();
        _shell.Chapters.Delete(chapter.Id);
        _loadedChapter = null;
        HasChapter = false;

        Chapters.Clear();
        foreach (var existing in _shell.Chapters.GetByProject(_project.Id))
        {
            Chapters.Add(existing);
        }

        if (Chapters.Count > 0)
        {
            var next = Chapters[Math.Clamp(index, 0, Chapters.Count - 1)];
            _suppress = true;
            SelectedChapter = next;
            _suppress = false;
            LoadChapter(next);
        }
        else
        {
            _suppress = true;
            SelectedChapter = null;
            _suppress = false;
            ClearEditor();
        }

        ErrorMessage = null;
    }

    public void ImportChapter(string title, string text)
    {
        if (IsBusy)
        {
            return;
        }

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
    public ResourceImportResult ImportResources(string path) => ImportResources(new[] { path });

    public ResourceImportResult ImportResources(IReadOnlyList<string> paths)
    {
        var importer = new ResourceImportService(_shell.Glossary, _shell.TranslationMemory);
        var result = importer.ImportMany(_project.Id, paths, _project.SourceLanguage, _project.TargetLanguage);
        if (result.Success)
        {
            ReloadGlossary();
            RefreshTm();
        }

        return result;
    }

    public bool FlushNow() => _autosave.FlushOnce();

    [RelayCommand]
    private void Flush() => FlushNow();

    [RelayCommand]
    private async Task CheckGrammarAsync()
    {
        if (IsGrammarBusy)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(TargetText))
        {
            GrammarMessage = "Nada para verificar.";
            HasGrammarResult = true;
            return;
        }

        var service = _grammarFactory?.Invoke() ?? BuildGrammarService();
        if (service is null)
        {
            GrammarMessage = "Verificação gramatical indisponível";
            HasGrammarResult = true;
            return;
        }

        var segmentId = _segments.Count > 0 ? _segments[_currentIndex].Id : 0;
        IsGrammarBusy = true;
        try
        {
            var result = await service.CheckAsync(TargetText, _project.TargetLanguage);
            if (_segments.Count == 0 || _segments[_currentIndex].Id != segmentId)
            {
                return;
            }

            GrammarMessage = result.Message;
            HasGrammarResult = true;
        }
        finally
        {
            IsGrammarBusy = false;
        }
    }

    public IReadOnlyList<string> SuggestSpelling(string word)
        => _spellCheck.Suggest(_project.TargetLanguage, word, 5);

    public void AddSpellingWord(string word)
    {
        if (_spellCheck.AddWord(_project.TargetLanguage, word))
        {
            RefreshSpelling();
        }
    }

    private void ScheduleSpelling()
    {
        _spellTimer.Stop();
        _spellTimer.Start();
    }

    /// <summary>Flushes the debounced spelling pass (tests and immediate callers).</summary>
    public void RefreshSpellingNow()
    {
        _spellTimer.Stop();
        RefreshSpelling();
    }

    private void RefreshSpelling()
    {
        var result = _spellCheck.Check(TargetText, _project.TargetLanguage);
        SpellErrors = result.Errors;
        IsSpellDictionaryMissing = !result.Available;
        SpellDictionaryMessage = result.Available ? string.Empty : result.Error ?? string.Empty;
    }

    [RelayCommand]
    private void ClearGrammar()
    {
        GrammarMessage = string.Empty;
        HasGrammarResult = false;
    }

    private GrammarService? BuildGrammarService()
    {
        if (_shell.Settings.Get("offline") == "true")
        {
            return null;
        }

        var provider = _shell.ProviderSettings.GetActive();
        if (provider is null)
        {
            return null;
        }

        var key = _shell.ProviderSettings.GetApiKey(provider);
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        return new GrammarService(new OpenAiChatCompletionClient(key, provider.Endpoint, provider.Model));
    }

    public void Dispose()
    {
        _translationCts?.Cancel();
        _translationCts?.Dispose();
        _spellTimer.Stop();
        _autosave.Dispose();
    }

    /// <summary>Wraps (or toggles off) the current selection in an inline tag (AD-001) and returns the caret.</summary>
    public MainWindowViewModel Shell => _shell;

    public Project Project => _project;

    public long ProjectId => _project.Id;

    /// <summary>Called after the glossary manager closes so the panel reflects the new terms.</summary>
    public void ReloadGlossary()
    {
        _glossary = _shell.Glossary.GetByProject(_project.Id);
        _glossaryMatches = _segments.Count == 0
            ? Array.Empty<GlossaryMatch>()
            : GlossaryMatcher.Find(_glossary, _segments[_currentIndex].Source, _project.GlossaryThreshold);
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

        if (IsBusy)
        {
            // B1: an in-flight translation still owns the loaded chapter.
            _suppress = true;
            SelectedChapter = _loadedChapter;
            _suppress = false;
            return;
        }

        LoadChapter(value);
    }

    partial void OnSelectedRowChanged(SegmentRowViewModel? value)
    {
        if (_suppress || value is null || _segments.Count == 0 || IsBusy)
        {
            return;
        }

        var index = value.Number - 1;
        if (index == _currentIndex || index < 0 || index >= _segments.Count)
        {
            return;
        }

        if (!FlushNow())
        {
            ErrorMessage = "Não foi possível salvar o segmento; a navegação foi mantida.";
            HasError = true;
            return;
        }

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
        ScheduleSpelling();

        if (ShowContextView && ContextMode == "Traduzido")
        {
            UpdateContext();
        }

        if (HasSearched)
        {
            SearchResults.Clear();
            HasSearchResults = false;
            HasSearched = false;
            SearchSummary = string.Empty;
        }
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
        _glossaryMatches = _segments.Count == 0
            ? Array.Empty<GlossaryMatch>()
            : GlossaryMatcher.Find(_glossary, _segments[_currentIndex].Source, _project.GlossaryThreshold);
        RefreshGlossary();
        RefreshQa();
    }

    [RelayCommand]
    private async Task TranslateAsync()
    {
        if (_segments.Count == 0 || IsBusy)
        {
            return;
        }

        FlushNow();
        IsBusy = true;
        var usageProvider = _shell.ProviderSettings.GetActive();
        _translationCts?.Dispose();
        _translationCts = new CancellationTokenSource();
        try
        {
            var service = BuildTranslationService();
            var outcome = await service.TranslateAsync(
                _project.Id,
                _segments[_currentIndex].Source,
                _project.TmThreshold,
                _translationCts.Token);
            ApplyOutcome(outcome, usageProvider);
            UpdateTranslationHints();
        }
        finally
        {
            _translationCts?.Dispose();
            _translationCts = null;
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task NovaTraducaoAsync()
    {
        if (_segments.Count == 0 || IsBusy)
        {
            return;
        }

        HasSuggestion = false;
        PendingSuggestion = null;
        FlushNow();
        IsBusy = true;
        var usageProvider = _shell.ProviderSettings.GetActive();
        _translationCts?.Dispose();
        _translationCts = new CancellationTokenSource();
        try
        {
            var service = BuildTranslationService();
            var outcome = await service.TranslateByMachineAsync(
                _segments[_currentIndex].Source,
                _translationCts.Token);
            ApplyOutcome(outcome, usageProvider);
            UpdateTranslationHints();
        }
        finally
        {
            _translationCts?.Dispose();
            _translationCts = null;
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void ReutilizarSugestao()
    {
        if (PendingSuggestion is null)
        {
            return;
        }

        TargetText = PendingSuggestion;
        SelectStatus(SegmentStatus.Translated);
        HasSuggestion = false;
        PendingSuggestion = null;
    }

    [RelayCommand]
    private void EditarSugestao()
    {
        if (PendingSuggestion is null)
        {
            return;
        }

        TargetText = PendingSuggestion;
        SelectStatus(SegmentStatus.Draft);
        HasSuggestion = false;
        PendingSuggestion = null;
    }

    [RelayCommand]
    private void SaveContext()
    {
        var value = FixedContext.Trim();
        new ProjectSettingsService(_shell.Projects).SetFixedContext(_project.Id, value);
        _project.FixedContext = value;
        FixedContext = value;
        ErrorMessage = null;
    }

    [RelayCommand]
    private void SaveCurrency()
    {
        var value = CurrencySymbol.Trim();
        if (value.Length > 8)
        {
            ErrorMessage = "O símbolo da moeda deve ter até 8 caracteres.";
            HasError = true;
            return;
        }

        new ProjectSettingsService(_shell.Projects).SetCurrencySymbol(_project.Id, value);
        _project.CurrencySymbol = value;
        CurrencySymbol = value;
        ErrorMessage = null;
        HasError = false;
        UpdateTranslationHints();
    }

    private TranslationService BuildTranslationService()
    {
        if (_translationFactory is not null)
        {
            return _translationFactory();
        }

        var offline = _shell.Settings.Get("offline") == "true";
        var email = _shell.Settings.Get("mymemory_email");
        var provider = _shell.ProviderSettings.GetActive();

        ITranslator? llm = null;
        if (provider is not null)
        {
            var apiKey = _shell.ProviderSettings.GetApiKey(provider);
            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                var prefix = PromptBuilder.Build(_project, _glossary, string.Empty).StablePrefix;
                llm = new OpenAiTranslator(
                    new OpenAiChatCompletionClient(apiKey, provider.Endpoint, provider.Model),
                    prefix);
            }
        }

        var myMemory = new MyMemoryClient(
            _shell.Http,
            new MyMemoryQuota(_shell.Settings),
            () => email,
            _project.SourceLanguage,
            _project.TargetLanguage);

        return new TranslationService(_shell.TranslationMemory, llm, myMemory, () => offline);
    }

    private void ApplyOutcome(TranslationOutcome outcome, LlmProvider? usageProvider)
    {
        switch (outcome.Kind)
        {
            case TranslationOutcomeKind.Exact:
            case TranslationOutcomeKind.Translated:
                TargetText = outcome.Target ?? string.Empty;
                SelectStatus(SegmentStatus.Translated);
                HasSuggestion = false;
                PendingSuggestion = null;
                ErrorMessage = null;
                if (outcome.Kind == TranslationOutcomeKind.Translated)
                {
                    RecordUsage(outcome, usageProvider);
                }

                break;
            case TranslationOutcomeKind.Suggestion:
                PendingSuggestion = outcome.Target;
                SuggestionLabel = $"Sugestão da TM ({outcome.Score:P0})";
                HasSuggestion = true;
                ErrorMessage = null;
                break;
            case TranslationOutcomeKind.Offline:
            case TranslationOutcomeKind.Error:
                ErrorMessage = outcome.Message;
                break;
        }
    }

    private void SelectStatus(SegmentStatus status)
    {
        var option = StatusOptions.FirstOrDefault(item => item.Value == status);
        if (option is not null)
        {
            SelectedStatusOption = option;
        }
    }

    private void RecordUsage(TranslationOutcome outcome, LlmProvider? provider)
    {
        // The provider is the one captured when the call started, not whichever is active at the end.
        if (provider is null || outcome.PromptTokens <= 0)
        {
            return;
        }

        _shell.UsageService.Record(
            _project,
            provider,
            outcome.PromptTokens,
            outcome.CompletionTokens,
            outcome.CachedTokens);
        UpdateTranslationHints();
    }

    private void UpdateTranslationHints()
    {
        var provider = _shell.ProviderSettings.GetActive();
        var hasLlm = provider is not null && !string.IsNullOrWhiteSpace(_shell.ProviderSettings.GetApiKey(provider));
        IsOffline = _shell.Settings.Get("offline") == "true";
        IsMyMemoryHint = !hasLlm && !IsOffline;
        IsQuotaWarning = IsMyMemoryHint &&
                         new MyMemoryQuota(_shell.Settings).IsWarning(_shell.Settings.Get("mymemory_email"));

        var project = _shell.UsageService.GetProjectSummary(_project.Id);
        var session = _shell.UsageService.GetSessionSummary();
        HasUsage = project.Calls > 0 || session.Calls > 0;
        var sessionLabel = session.Calls == 1 ? "1 chamada" : $"{session.Calls} chamadas";
        var projectLabel = project.Calls == 1 ? "1 chamada" : $"{project.Calls} chamadas";
        var currency = !string.IsNullOrWhiteSpace(_project.CurrencySymbol)
            ? _project.CurrencySymbol
            : (_shell.Settings.Get("currency_symbol") is { Length: > 0 } symbol ? symbol : "US$");
        UsageText = HasUsage
            ? $"sessão {sessionLabel} · {currency} {session.Cost:0.0000} · cache {session.CacheHitRate:P0} | " +
              $"projeto {projectLabel} · {currency} {project.Cost:0.0000} · cache {project.CacheHitRate:P0}"
            : string.Empty;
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
        // B1: an in-flight translation owns the current segment until it completes.
        if (_segments.Count == 0 || IsBusy)
        {
            return;
        }

        if (!await _autosave.FlushAsync())
        {
            ErrorMessage = "Não foi possível salvar o segmento; a navegação foi mantida.";
            HasError = true;
            return;
        }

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
        _loadedChapter = chapter;
        HasChapter = true;
        _segments = _shell.Segments.GetByChapter(chapter.Id).ToList();
        ClearChapterQa();
        SearchResults.Clear();
        HasSearchResults = false;
        HasSearched = false;
        SearchSummary = string.Empty;
        ReplaceFind = string.Empty;
        ReplaceSummary = string.Empty;
        HasReplaceSummary = false;
        IsReplacePending = false;
        _pendingReplace = null;
        _replaceCursorSegment = 0;
        _replaceCursorIndex = 0;
        _currentIndex = 0;
        var savedSegment = _segments.FindIndex(segment => segment.Id == _project.LastSegmentId);
        if (savedSegment >= 0)
        {
            _currentIndex = savedSegment;
        }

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

        if (_loadedChapter is not null)
        {
            var counts = _shell.SegmentNotes.CountsByChapter(_loadedChapter.Id);
            foreach (var row in SegmentRows)
            {
                row.NoteCount = counts.TryGetValue(row.Id, out var count) ? count : 0;
            }
        }
    }

    private void LoadCurrent()
    {
        HasSuggestion = false;
        PendingSuggestion = null;
        HasGrammarResult = false;
        GrammarMessage = string.Empty;
        var segment = _segments[_currentIndex];
        _suppress = true;
        SourceText = segment.Source;
        TargetText = segment.Target;
        SelectedStatusOption = StatusOptions.First(option => option.Value == segment.Status);
        SelectedRow = SegmentRows.Count > _currentIndex ? SegmentRows[_currentIndex] : null;
        _suppress = false;

        _undo.Reset(segment.Target);
        NewNoteText = string.Empty;
        CurrentSegmentNumber = _currentIndex + 1;
        RefreshPanels();
        SavePosition();
    }

    /// <summary>Persists the current chapter/segment so the next open returns to the same place.</summary>
    private void SavePosition()
    {
        if (_loadedChapter is null || _segments.Count == 0)
        {
            return;
        }

        var segmentId = _segments[_currentIndex].Id;
        if (_project.LastChapterId == _loadedChapter.Id && _project.LastSegmentId == segmentId)
        {
            return;
        }

        _project.LastChapterId = _loadedChapter.Id;
        _project.LastSegmentId = segmentId;
        _shell.Projects.UpdateLastPosition(_project.Id, _loadedChapter.Id, segmentId);
    }

    /// <summary>
    /// One list for every panel that depends on the current segment and its text. Edit paths call
    /// this instead of hand-picking a subset, so a source change cannot leave the TM/glossary stale.
    /// </summary>
    private void RefreshPanels()
    {
        if (_segments.Count > 0)
        {
            _glossaryMatches = GlossaryMatcher.Find(_glossary, _segments[_currentIndex].Source, _project.GlossaryThreshold);
        }
        else
        {
            _glossaryMatches = Array.Empty<GlossaryMatch>();
        }

        UpdateProgress();
        RefreshTm();
        RefreshGlossary();
        RefreshQa();
        RefreshNotes();
        RefreshSpelling();
        UpdateContext();
    }

    [RelayCommand]
    private void ShowSegmentMode() => ShowContextView = false;

    [RelayCommand]
    private void ShowContextMode() => ShowContextView = true;

    partial void OnShowContextViewChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowOriginalView));
        if (value)
        {
            UpdateContext();
        }
    }

    partial void OnContextModeChanged(string value) => UpdateContext();

    private void UpdateContext()
    {
        ContextLines.Clear();
        if (_segments.Count == 0)
        {
            return;
        }

        // One entry per paragraph: the current one plus one before and one after. Sentences inside
        // a paragraph are joined, so the view never falls back to per-segment lines.
        var paragraphs = _segments
            .GroupBy(segment => segment.Paragraph)
            .OrderBy(group => group.Key)
            .ToList();
        var currentIndex = paragraphs.FindIndex(group => group.Key == _segments[_currentIndex].Paragraph);
        if (currentIndex < 0)
        {
            return;
        }

        var start = Math.Max(0, currentIndex - 1);
        var end = Math.Min(paragraphs.Count - 1, currentIndex + 1);
        for (var index = start; index <= end; index++)
        {
            var text = string.Join(
                " ",
                paragraphs[index]
                    .Select(segment => ContextMode == "Traduzido" ? segment.Target : segment.Source)
                    .Where(part => !string.IsNullOrWhiteSpace(part)));
            if (text.Length > 0)
            {
                ContextLines.Add(new ContextLineViewModel(text, index == currentIndex));
            }
        }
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

        // An import or a segment change must not leave the panel showing a stale search.
        if (HasTmSearch)
        {
            SearchTm();
        }
    }

    private void RefreshGlossary()
    {
        GlossaryHits.Clear();
        if (_segments.Count == 0)
        {
            HasGlossaryHits = false;
            return;
        }

        foreach (var match in _glossaryMatches)
        {
            GlossaryHits.Add(new GlossaryHitViewModel(match, GlossaryHits.Count + 1));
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
        var issues = SegmentQa.Check(segment, _glossary, _project.GlossaryThreshold, _glossaryMatches);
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
    private void NextStatus() => CycleStatus(1);

    [RelayCommand]
    private void PreviousStatus() => CycleStatus(-1);

    private void CycleStatus(int delta)
    {
        if (IsBusy || _segments.Count == 0 || StatusOptions.Count == 0)
        {
            return;
        }

        var current = SelectedStatusOption;
        var index = current is null
            ? 0
            : StatusOptions.ToList().FindIndex(option => option.Value == current.Value);
        if (index < 0)
        {
            index = 0;
        }

        var next = (index + delta + StatusOptions.Count) % StatusOptions.Count;
        SelectedStatusOption = StatusOptions[next];
    }

    [RelayCommand]
    private void RunChapterQa()
    {
        FlushNow();
        ChapterQaGroups.Clear();
        if (_segments.Count == 0)
        {
            HasChapterQa = false;
            ChapterQaSummary = "Nenhum segmento para verificar";
            return;
        }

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
        if (IsBusy)
        {
            return;
        }

        var index = number - 1;
        if (index < 0 || index >= _segments.Count || index == _currentIndex)
        {
            return;
        }

        if (!FlushNow())
        {
            ErrorMessage = "Não foi possível salvar o segmento; a navegação foi mantida.";
            HasError = true;
            return;
        }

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
        RefreshPanels();

        if (HasSearched)
        {
            SearchResults.Clear();
            HasSearchResults = false;
            HasSearched = false;
            SearchSummary = string.Empty;
        }
    }

    private void ScheduleSave()
    {
        if (_segments.Count == 0)
        {
            return;
        }

        var segment = _segments[_currentIndex];
        var id = segment.Id;
        var source = segment.Source;
        var target = segment.Target;
        var status = segment.Status;

        _autosave.Schedule(() =>
        {
            _shell.Segments.UpdateTarget(id, target, status);
            SaveToTranslationMemory(source, target, status);
            return Task.CompletedTask;
        });
    }

    /// <summary>
    /// Feeds finished work to the TM after the same debounce/flush as the segment write. Draft and
    /// needs-review text is excluded, so unreviewed typing never becomes a future suggestion.
    /// </summary>
    /// <summary>
    /// Inserts the target of the Nth glossary hit at the given selection and returns the new caret
    /// position. Used by the Ctrl+1..9 shortcuts.
    /// </summary>
    public int? InsertGlossaryTerm(int index, int selectionStart, int selectionLength)
    {
        if (IsBusy || index < 0 || index >= GlossaryHits.Count)
        {
            return null;
        }

        var term = GlossaryHits[index].Target;
        if (string.IsNullOrEmpty(term))
        {
            return null;
        }

        var escaped = InlineTags.Escape(term);
        var current = TargetText ?? string.Empty;
        var start = Math.Clamp(selectionStart, 0, current.Length);
        var length = Math.Clamp(selectionLength, 0, current.Length - start);
        TargetText = current.Remove(start, length).Insert(start, escaped);
        return start + escaped.Length;
    }

    private void SaveToTranslationMemory(string source, string target, SegmentStatus status)
    {
        if (status is not (SegmentStatus.Translated or SegmentStatus.Approved))
        {
            return;
        }

        _shell.TranslationMemory.Upsert(_project.Id, source, target);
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

        var statistics = StatisticsService.Calculate(_segments);
        StatsSegments = statistics.TotalSegments;
        StatsSourceWords = statistics.SourceWords;
        StatsSourceCharacters = statistics.SourceCharacters;
        StatsTargetWords = statistics.TargetWords;
        StatsTargetCharacters = statistics.TargetCharacters;
        StatsPercentTranslated = statistics.PercentTranslated;
    }

    public bool HasBilingualExportSuccess => HasBilingualExportMessage && !HasBilingualExportError;

    partial void OnHasBilingualExportMessageChanged(bool value) => OnPropertyChanged(nameof(HasBilingualExportSuccess));

    partial void OnHasBilingualExportErrorChanged(bool value) => OnPropertyChanged(nameof(HasBilingualExportSuccess));

    public void ResetBilingualExportState()
    {
        BilingualExportMessage = string.Empty;
        HasBilingualExportMessage = false;
        HasBilingualExportError = false;
    }

    public ExportResult ExportBilingual(string path)
    {
        if (_segments.Count == 0)
        {
            BilingualExportMessage = "Nenhum segmento para exportar.";
            HasBilingualExportMessage = true;
            HasBilingualExportError = true;
            return ExportResult.Fail(BilingualExportMessage);
        }

        var layout = SelectedBilingualLayout == "Intercalado"
            ? BilingualLayout.Interleaved
            : BilingualLayout.SideBySide;
        var result = SelectedBilingualFormat == "DOCX"
            ? BilingualExporter.ExportDocx(_segments, path, layout)
            : BilingualExporter.ExportHtml(_segments, path, layout);

        BilingualExportMessage = result.Success ? "Arquivo exportado." : result.Error!;
        HasBilingualExportMessage = true;
        HasBilingualExportError = !result.Success;
        return result;
    }

    [RelayCommand]
    private void SearchTm()
    {
        TmSearchResults.Clear();
        HasTmSearchResults = false;
        HasTmSearch = true;

        if (string.IsNullOrWhiteSpace(TmSearchText))
        {
            TmSearchSummary = "Informe o termo a buscar.";
            return;
        }

        foreach (var hit in _shell.TranslationMemory.SearchText(_project.Id, TmSearchText.Trim(), 50))
        {
            TmSearchResults.Add(new TmSearchHitViewModel(hit, ApplySuggestion));
        }

        HasTmSearchResults = TmSearchResults.Count > 0;
        HasTmSearchNoResults = !HasTmSearchResults;
        TmSearchSummary = TmSearchResults.Count switch
        {
            0 => "Nenhuma entrada.",
            1 => "1 entrada.",
            var count => $"{count} entradas."
        };
    }

    [RelayCommand]
    private void Search()
    {
        SearchResults.Clear();
        HasSearchResults = false;
        HasSearched = true;

        if (string.IsNullOrWhiteSpace(SearchText))
        {
            SearchSummary = "Informe o termo a buscar.";
            return;
        }

        foreach (var hit in SearchService.Search(_segments, SearchText))
        {
            SearchResults.Add(new SearchHitViewModel(hit, ActivateSearchHit));
        }

        HasSearchResults = SearchResults.Count > 0;
        SearchSummary = SearchResults.Count switch
        {
            0 => "Nenhuma ocorrência.",
            1 => "1 ocorrência.",
            var count => $"{count} ocorrências."
        };
    }

    public void ActivateSearchHit(SearchHitViewModel hit)
    {
        if (IsBusy)
        {
            return;
        }

        var index = _segments.FindIndex(segment => segment.Id == hit.Hit.SegmentId);
        if (index < 0)
        {
            return;
        }

        if (index != _currentIndex)
        {
            FlushNow();
            _currentIndex = index;
            LoadCurrent();
        }

        SearchHitActivated?.Invoke(hit.Hit);
    }

    partial void OnReplaceFindChanged(string value) => ResetReplaceCursor();

    partial void OnSelectedReplaceScopeChanged(string value) => ResetReplaceCursor();

    private void ResetReplaceCursor()
    {
        _replaceCursorSegment = 0;
        _replaceCursorIndex = 0;
        _pendingReplace = null;
        IsReplacePending = false;
    }

    [RelayCommand]
    private void ReplaceAll()
    {
        if (IsBusy)
        {
            return;
        }

        FlushNow();

        if (string.IsNullOrWhiteSpace(ReplaceFind))
        {
            ReplaceSummary = "Informe o texto a localizar.";
            HasReplaceSummary = true;
            return;
        }

        var source = ReplacingSource;
        var total = 0;
        var changed = new List<Segment>();
        for (var i = 0; i < _segments.Count; i++)
        {
            var segment = _segments[i];
            var original = source ? segment.Source : segment.Target;
            var result = ReplaceService.ReplaceAll(original, ReplaceFind.Trim(), ReplaceWith);
            if (result.Replacements == 0)
            {
                continue;
            }

            total += result.Replacements;
            if (source)
            {
                segment.Source = result.Text;
            }
            else
            {
                segment.Target = result.Text;
                segment.Status = SegmentEditing.StatusForText(result.Text, segment.Status);
            }

            segment.UpdatedAt = DateTimeOffset.UtcNow;
            changed.Add(segment);
        }

        _shell.Segments.UpdateMany(changed, source);

        if (total == 0)
        {
            ReplaceSummary = "Nenhuma ocorrência.";
            HasReplaceSummary = true;
            return;
        }

        ReplaceSummary = total == 1 ? "1 substituição." : $"{total} substituições.";
        HasReplaceSummary = true;
        IsReplacePending = false;
        _pendingReplace = null;

        if (source)
        {
            RebuildSegmentRows();
            _suppress = true;
            SelectedRow = SegmentRows.Count > _currentIndex ? SegmentRows[_currentIndex] : null;
            SourceText = _segments.Count > 0 ? _segments[_currentIndex].Source : string.Empty;
            _suppress = false;
            RefreshPanels();
        }
        else
        {
            for (var i = 0; i < _segments.Count; i++)
            {
                SegmentRows[i].Sync(_segments[i].Target, _segments[i].Status);
            }

            _suppress = true;
            TargetText = _segments.Count > 0 ? _segments[_currentIndex].Target : string.Empty;
            _suppress = false;
            SyncStatusOption(_segments.Count > 0 ? _segments[_currentIndex].Status : SegmentStatus.Empty);
            RefreshPanels();
        }

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            Search();
        }
    }

    [RelayCommand]
    private void ReplaceNext()
    {
        if (IsBusy)
        {
            return;
        }

        FlushNow();

        if (string.IsNullOrWhiteSpace(ReplaceFind))
        {
            ReplaceSummary = "Informe o texto a localizar.";
            HasReplaceSummary = true;
            return;
        }

        if (!TryFindNextReplace(out var pending))
        {
            ReplaceSummary = "Nenhuma ocorrência.";
            HasReplaceSummary = true;
            return;
        }

        _pendingReplace = pending;
        if (pending.SegmentIndex != _currentIndex)
        {
            _currentIndex = pending.SegmentIndex;
            LoadCurrent();
        }

        var segment = _segments[pending.SegmentIndex];
        SearchHitActivated?.Invoke(new SearchHit(
            segment.Id,
            segment.Ordinal,
            pending.Source ? SearchService.Original : SearchService.Translated,
            string.Empty,
            0,
            pending.MatchLength,
            pending.MatchIndex,
            1));

        PendingReplaceLabel = $"Substituir no segmento {pending.SegmentIndex + 1}?";
        IsReplacePending = true;
        ReplaceSummary = string.Empty;
        HasReplaceSummary = false;
    }

    [RelayCommand]
    private void ConfirmReplace()
    {
        if (IsBusy)
        {
            return;
        }

        FlushNow();

        if (_pendingReplace is not { } pending)
        {
            return;
        }

        var segment = _segments[pending.SegmentIndex];
        var text = pending.Source ? segment.Source : segment.Target;
        var expected = ReplaceFind.Trim();
        if (pending.MatchIndex < 0 ||
            pending.MatchIndex + pending.MatchLength > text.Length ||
            !string.Equals(
                text.Substring(pending.MatchIndex, pending.MatchLength),
                expected,
                StringComparison.OrdinalIgnoreCase))
        {
            _pendingReplace = null;
            IsReplacePending = false;
            ReplaceSummary = "O texto mudou; execute a busca novamente.";
            HasReplaceSummary = true;
            return;
        }

        var updated = text[..pending.MatchIndex] + (ReplaceWith ?? string.Empty) + text[(pending.MatchIndex + pending.MatchLength)..];

        if (pending.Source)
        {
            segment.Source = updated;
            _shell.Segments.UpdateSource(segment.Id, updated);
            RebuildSegmentRows();
            _suppress = true;
            SelectedRow = SegmentRows.Count > _currentIndex ? SegmentRows[_currentIndex] : null;
            SourceText = _segments.Count > 0 ? _segments[_currentIndex].Source : string.Empty;
            _suppress = false;
            UpdateProgress();
            RefreshQa();
        }
        else
        {
            segment.Target = updated;
            segment.Status = SegmentEditing.StatusForText(updated, segment.Status);
            _shell.Segments.UpdateTarget(segment.Id, updated, segment.Status);
            SegmentRows[pending.SegmentIndex].Sync(updated, segment.Status);

            if (pending.SegmentIndex == _currentIndex)
            {
                _suppress = true;
                TargetText = updated;
                _suppress = false;
                SyncStatusOption(segment.Status);
                UpdateProgress();
                RefreshQa();
                RefreshSpelling();
            }
        }

        segment.UpdatedAt = DateTimeOffset.UtcNow;
        _replaceCursorSegment = pending.SegmentIndex;
        _replaceCursorIndex = pending.MatchIndex + (ReplaceWith?.Length ?? 0);
        _pendingReplace = null;
        IsReplacePending = false;
        ReplaceSummary = "1 substituição.";
        HasReplaceSummary = true;

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            Search();
        }
    }

    [RelayCommand]
    private void CancelReplace()
    {
        _pendingReplace = null;
        IsReplacePending = false;
        ReplaceSummary = "Substituição cancelada.";
        HasReplaceSummary = true;
    }

    private bool TryFindNextReplace(out PendingReplace pending)
    {
        var source = ReplacingSource;
        var needle = ReplaceFind.Trim();
        var start = Math.Clamp(_replaceCursorSegment, 0, Math.Max(0, _segments.Count - 1));

        for (var i = start; i < _segments.Count; i++)
        {
            var text = source ? _segments[i].Source : _segments[i].Target;
            var from = i == start ? Math.Clamp(_replaceCursorIndex, 0, text.Length) : 0;
            var index = text.IndexOf(needle, from, StringComparison.OrdinalIgnoreCase);
            if (index >= 0)
            {
                pending = new PendingReplace(i, source, index, needle.Length);
                return true;
            }
        }

        pending = null!;
        return false;
    }

    private static string NoteAuthor =>
        string.IsNullOrWhiteSpace(Environment.UserName) ? "Tradutor" : Environment.UserName;

    [RelayCommand]
    private void AddNote()
    {
        var text = NewNoteText?.Trim();
        if (string.IsNullOrEmpty(text) || _segments.Count == 0)
        {
            return;
        }

        _shell.SegmentNotes.Create(new SegmentNote
        {
            SegmentId = _segments[_currentIndex].Id,
            Text = text,
            Author = NoteAuthor,
            CreatedAt = DateTimeOffset.Now,
            Resolved = false
        });

        NewNoteText = string.Empty;
        RefreshNotes();
    }

    private void ResolveNote(SegmentNoteViewModel note)
    {
        _shell.SegmentNotes.SetResolved(note.Id, !note.Resolved);
        RefreshNotes();
    }

    private void DeleteNote(SegmentNoteViewModel note)
    {
        _shell.SegmentNotes.Delete(note.Id);
        RefreshNotes();
    }

    private void RefreshNotes()
    {
        SegmentNotes.Clear();
        HasNotes = false;

        if (_segments.Count == 0)
        {
            return;
        }

        var segmentId = _segments[_currentIndex].Id;
        foreach (var note in _shell.SegmentNotes.GetBySegment(segmentId))
        {
            SegmentNotes.Add(new SegmentNoteViewModel(note, ResolveNote, DeleteNote));
        }

        HasNotes = SegmentNotes.Count > 0;
        if (SelectedRow is { } row)
        {
            row.NoteCount = SegmentNotes.Count(note => !note.Resolved);
        }
    }

    private void ClearEditor()
    {
        HasSuggestion = false;
        PendingSuggestion = null;
        _segments = new List<Segment>();
        SegmentRows.Clear();
        TmSuggestions.Clear();
        GlossaryHits.Clear();
        QaIssues.Clear();
        SegmentNotes.Clear();
        HasNotes = false;
        NewNoteText = string.Empty;
        HasGrammarResult = false;
        GrammarMessage = string.Empty;
        SpellErrors = [];
        IsSpellDictionaryMissing = false;
        SpellDictionaryMessage = string.Empty;
        SearchResults.Clear();
        HasSearchResults = false;
        HasSearched = false;
        SearchSummary = string.Empty;
        ReplaceFind = string.Empty;
        ReplaceSummary = string.Empty;
        HasReplaceSummary = false;
        IsReplacePending = false;
        _pendingReplace = null;
        _replaceCursorSegment = 0;
        _replaceCursorIndex = 0;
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
        HasChapter = false;
        CurrentSegmentNumber = 0;
        ContextLines.Clear();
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

        var version = Interlocked.Increment(ref _saveStateVersion);
        if (Dispatcher.UIThread.CheckAccess())
        {
            if (version == Interlocked.Read(ref _saveStateVersion))
            {
                SaveState = label;
            }
        }
        else
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (version == Interlocked.Read(ref _saveStateVersion))
                {
                    SaveState = label;
                }
            });
        }
    }
}
