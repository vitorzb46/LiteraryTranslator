using System.ComponentModel;
using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using LiteraryTranslator.Services;

namespace LiteraryTranslator.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    [ObservableProperty]
    private ObservableObject _currentView = null!;

    [ObservableProperty]
    private string _themeLabel = "Sistema";

    [ObservableProperty]
    private bool _isDarkTheme;

    [ObservableProperty]
    private bool _isEditorBusy;

    /// <summary>Shown in the window title bar: the open project, or the app name on the library screen.</summary>
    [ObservableProperty]
    private string _shellTitle = "LiteraryTranslator";

    private string _themePreference = "System";

    public AppDatabase Database { get; }

    public ProjectRepository Projects { get; }

    public ChapterRepository Chapters { get; }

    public SegmentRepository Segments { get; }

    public SegmentNoteRepository SegmentNotes { get; }

    public SpellCheckService SpellCheck { get; }

    public GlossaryRepository Glossary { get; }

    public TmRepository TranslationMemory { get; }

    public ProjectResourceRepository ProjectResources { get; }

    public AppSettingsRepository Settings { get; }

    public LlmProviderRepository LlmProviders { get; }

    public ProviderService ProviderSettings { get; }

    public UsageRepository Usage { get; }

    public UsageService UsageService { get; }

    public BackupService Backups { get; }

    public HttpClient Http { get; } = new() { BaseAddress = new Uri("https://api.mymemory.translated.net/") };

    public MainWindowViewModel() : this(new AppDatabase(AppPaths.DatabasePath))
    {
    }

    public MainWindowViewModel(AppDatabase database)
    {
        Database = database;
        Database.EnsureCreated();

        Projects = new ProjectRepository(Database);
        Chapters = new ChapterRepository(Database);
        Segments = new SegmentRepository(Database);
        SegmentNotes = new SegmentNoteRepository(Database);
        SpellCheck = new SpellCheckService(AppPaths.DictionariesDirectory);
        Glossary = new GlossaryRepository(Database);
        TranslationMemory = new TmRepository(Database);
        ProjectResources = new ProjectResourceRepository(Database);
        Settings = new AppSettingsRepository(Database);
        LlmProviders = new LlmProviderRepository(Database);
        ProviderSettings = new ProviderService(LlmProviders, new WindowsCredentialStore());
        Usage = new UsageRepository(Database);
        UsageService = new UsageService(Usage);
        Backups = new BackupService(new ProjectSnapshotService(Database));

        LoadTheme();
        CurrentView = new ProjectsViewModel(this);
    }

    public string BackupDirectory =>
        Settings.Get("backup_directory") is { Length: > 0 } custom ? custom : AppPaths.BackupDirectory;

    private System.Threading.Timer? _backupTimer;

    /// <summary>S5-8: catches up the daily per-project backup without blocking the UI.</summary>
    public void RunStartupBackup()
    {
        var directory = BackupDirectory;
        var projects = Projects.GetAll();
        _ = Task.Run(() => RunDailyBackups(projects, directory));

        // An app kept open for days also gets its daily copy, not only on the next start.
        _backupTimer ??= new System.Threading.Timer(
            _ => RunDailyBackups(Projects.GetAll(), BackupDirectory),
            null,
            TimeSpan.FromHours(6),
            TimeSpan.FromHours(6));
    }

    private void RunDailyBackups(IReadOnlyList<Project> projects, string directory)
    {
        foreach (var project in projects)
        {
            try
            {
                Backups.EnsureDailyBackup(project.Id, directory, DateTimeOffset.Now);
            }
            catch
            {
                // A backup failure must never block the editor.
            }
        }
    }

    private EditorViewModel? _activeEditor;

    public void ShowProjects()
    {
        if (_activeEditor?.IsBusy == true)
        {
            return;
        }

        FlushAndDisposeEditor();
        ShellTitle = "LiteraryTranslator";
        CurrentView = new ProjectsViewModel(this);
    }

    [RelayCommand]
    private void GoToProjects() => ShowProjects();

    public void OpenProject(Project project)
    {
        if (_activeEditor?.IsBusy == true)
        {
            return;
        }

        FlushAndDisposeEditor();
        ShellTitle = project.Name;
        var editor = new EditorViewModel(this, project);
        editor.PropertyChanged += OnEditorPropertyChanged;
        _activeEditor = editor;
        IsEditorBusy = editor.IsBusy;
        CurrentView = editor;
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EditorViewModel.IsBusy) && sender is EditorViewModel editor)
        {
            IsEditorBusy = editor.IsBusy;
        }
    }

    /// <summary>Flushes the open editor even when it is no longer the current view.</summary>
    public void FlushActiveEditor() => _activeEditor?.FlushNow();

    private void FlushAndDisposeEditor()
    {
        if (_activeEditor is null)
        {
            return;
        }

        _activeEditor.PropertyChanged -= OnEditorPropertyChanged;
        _activeEditor.FlushNow();
        _activeEditor.Dispose();
        _activeEditor = null;
        IsEditorBusy = false;
    }

    [RelayCommand]
    private void ToggleTheme()
    {
        _themePreference = _themePreference == "Dark" ? "Light" : "Dark";
        Settings.Set("theme", _themePreference);
        ThemeService.Apply(_themePreference);
        ThemeLabel = _themePreference == "Dark" ? "Escuro" : "Claro";
        IsDarkTheme = _themePreference == "Dark";
    }

    private void LoadTheme()
    {
        var saved = Settings.Get("theme");
        if (saved is "Light" or "Dark")
        {
            _themePreference = saved;
            ThemeService.Apply(saved);
            ThemeLabel = saved == "Dark" ? "Escuro" : "Claro";
            IsDarkTheme = saved == "Dark";
        }
        else
        {
            ThemeService.Apply("System");
            ThemeLabel = "Sistema";
            IsDarkTheme = Application.Current?.ActualThemeVariant == ThemeVariant.Dark;
        }
    }
}
