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

    [ObservableProperty]
    private string? _status;

    [ObservableProperty]
    private bool _hasStatus;

    partial void OnStatusChanged(string? value) => HasStatus = !string.IsNullOrEmpty(value);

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
        var service = new ProjectService(_shell.Projects, _shell.ProjectResources);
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
            result.ReuseGlossaryFromProjectId,
            result.ReuseTmFromProjectId);

        Status = null;
        if (result.ImportFiles.Count > 0)
        {
            var importer = new ResourceImportService(_shell.Glossary, _shell.TranslationMemory);
            var glossary = 0;
            var tm = 0;
            string? error = null;
            foreach (var file in result.ImportFiles)
            {
                var import = importer.ImportAuto(project.Id, file, project.SourceLanguage, project.TargetLanguage);
                if (!import.Success)
                {
                    error = import.Error;
                    break;
                }

                glossary += import.GlossaryEntries;
                tm += import.TmUnits;
            }

            Status = error ?? $"Importado: {tm} memórias e {glossary} termos.";
        }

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
