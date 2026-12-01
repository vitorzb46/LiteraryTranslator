using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Services;

namespace LiteraryTranslator.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    [ObservableProperty]
    private ObservableObject _currentView = null!;

    [ObservableProperty]
    private string _themeLabel = "Sistema";

    private string _themePreference = "System";

    public AppDatabase Database { get; }

    public ProjectRepository Projects { get; }

    public ChapterRepository Chapters { get; }

    public SegmentRepository Segments { get; }

    public GlossaryRepository Glossary { get; }

    public TmRepository TranslationMemory { get; }

    public AppSettingsRepository Settings { get; }

    public MainWindowViewModel()
    {
        Database = new AppDatabase(AppPaths.DatabasePath);
        Database.EnsureCreated();

        Projects = new ProjectRepository(Database);
        Chapters = new ChapterRepository(Database);
        Segments = new SegmentRepository(Database);
        Glossary = new GlossaryRepository(Database);
        TranslationMemory = new TmRepository(Database);
        Settings = new AppSettingsRepository(Database);

        LoadTheme();
        CurrentView = new ProjectsViewModel(this);
    }

    public void ShowProjects() => CurrentView = new ProjectsViewModel(this);

    [RelayCommand]
    private void GoToProjects() => ShowProjects();

    public void OpenProject(Project project) => CurrentView = new EditorViewModel(this, project);

    [RelayCommand]
    private void ToggleTheme()
    {
        _themePreference = _themePreference == "Dark" ? "Light" : "Dark";
        Settings.Set("theme", _themePreference);
        ThemeService.Apply(_themePreference);
        ThemeLabel = _themePreference == "Dark" ? "Escuro" : "Claro";
    }

    private void LoadTheme()
    {
        var saved = Settings.Get("theme");
        if (saved is "Light" or "Dark")
        {
            _themePreference = saved;
            ThemeService.Apply(saved);
            ThemeLabel = saved == "Dark" ? "Escuro" : "Claro";
        }
        else
        {
            ThemeService.Apply("System");
            ThemeLabel = "Sistema";
        }
    }
}
