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

    [ObservableProperty]
    private bool _isConfirmingDelete;

    [ObservableProperty]
    private string _deletePrompt = string.Empty;

    private Project? _pendingDelete;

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

    public ProjectSettingsViewModel CreateSettings(Project project) => new(_shell.Projects, project);

    public void RequestDelete(Project project)
    {
        _pendingDelete = project;
        DeletePrompt = $"Excluir o projeto “{project.Name}” e todos os seus capítulos, segmentos, memória e dicionário?";
        IsConfirmingDelete = true;
    }

    [RelayCommand]
    private void CancelDelete()
    {
        _pendingDelete = null;
        IsConfirmingDelete = false;
        DeletePrompt = string.Empty;
    }

    [RelayCommand]
    private void ConfirmDelete()
    {
        if (_pendingDelete is null)
        {
            return;
        }

        var name = _pendingDelete.Name;
        _shell.Projects.Delete(_pendingDelete.Id);
        _pendingDelete = null;
        IsConfirmingDelete = false;
        DeletePrompt = string.Empty;
        Reload();
        SelectedProject = null;
        Status = $"Projeto “{name}” excluído.";
    }

    public void CreateProject(NewProjectResult result)
    {
        var importer = new ResourceImportService(_shell.Glossary, _shell.TranslationMemory);
        foreach (var file in result.ImportFiles)
        {
            var validation = importer.Validate(file);
            if (!validation.Success)
            {
                Status = validation.Error;
                return;
            }
        }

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
            var import = importer.ImportMany(project.Id, result.ImportFiles, project.SourceLanguage, project.TargetLanguage);
            Status = import.Success
                ? $"Importado: {import.TmUnits} memórias e {import.GlossaryEntries} termos."
                : import.Error;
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
