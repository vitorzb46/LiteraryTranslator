using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;

namespace LiteraryTranslator.ViewModels;

public partial class ProjectsViewModel : ObservableObject
{
    private readonly MainWindowViewModel _shell;

    [ObservableProperty]
    private Project? _selectedProject;

    public ProjectsViewModel(MainWindowViewModel shell)
    {
        _shell = shell;
        Reload();
    }

    public ObservableCollection<Project> Projects { get; } = new();

    public void Reload()
    {
        Projects.Clear();
        foreach (var project in _shell.Projects.GetAll())
        {
            Projects.Add(project);
        }
    }

    public IReadOnlyList<Project> GetOtherProjects() => _shell.Projects.GetAll();

    public void CreateProject(NewProjectResult result)
    {
        var service = new ProjectService(_shell.Projects, _shell.Glossary, _shell.TranslationMemory);
        var project = service.Create(
            new Project
            {
                Name = result.Name,
                SourceLanguage = result.SourceLanguage,
                TargetLanguage = result.TargetLanguage,
                Segmentation = result.Segmentation,
                FixedContext = result.FixedContext,
                AutoSaveDebounceMs = AutosaveSettings.DefaultDebounceMs
            },
            result.ReuseFromProjectId);

        Reload();
        SelectedProject = project;
    }

    [RelayCommand]
    public void OpenSelected()
    {
        if (SelectedProject is not null)
        {
            _shell.OpenProject(SelectedProject);
        }
    }
}
