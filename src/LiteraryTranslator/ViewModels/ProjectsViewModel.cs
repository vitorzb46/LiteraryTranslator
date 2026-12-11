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

    [ObservableProperty]
    private bool _isDictionaryBusy;

    [ObservableProperty]
    private string? _dictionaryMessage;

    [ObservableProperty]
    private bool _hasDictionaryMessage;

    [ObservableProperty]
    private bool _canRetryDictionary;

    [ObservableProperty]
    private double _dictionaryProgress;

    [ObservableProperty]
    private string? _dictionaryLanguageTag;

    private Project? _pendingDelete;
    private Project? _dictionaryProject;
    private CancellationTokenSource? _dictionaryCts;
    private SynchronizationContext? _dictionaryContext;
    private int _dictionaryVersion;

    partial void OnStatusChanged(string? value) => HasStatus = !string.IsNullOrEmpty(value);

    partial void OnDictionaryMessageChanged(string? value)
        => HasDictionaryMessage = !string.IsNullOrEmpty(value);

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

    public DictionaryInstaller Dictionaries => _shell.Dictionaries;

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
        StartDictionaryInstall(project);
    }

    /// <summary>
    /// S8: starts the target-language download after the project exists, without blocking creation.
    /// Any previous download is cancelled and its late result ignored.
    /// </summary>
    public void StartDictionaryInstall(Project project)
    {
        _dictionaryProject = project;
        _dictionaryContext = SynchronizationContext.Current;
        var tag = LanguageCatalog.Normalize(project.TargetLanguage);
        DictionaryLanguageTag = tag;
        InvalidateDictionaryOperation();
        CanRetryDictionary = false;

        if (tag.Length == 0)
        {
            DictionaryMessage = "Idioma de destino não definido.";
            return;
        }

        switch (_shell.Dictionaries.GetStatus(tag))
        {
            case DictionaryStatus.Installed:
                DictionaryMessage = null;
                return;
            case DictionaryStatus.Unavailable:
                DictionaryMessage = $"Sem dicionário para {tag}.";
                return;
        }

        var version = Volatile.Read(ref _dictionaryVersion);
        var cts = new CancellationTokenSource();
        _dictionaryCts = cts;
        IsDictionaryBusy = true;
        DictionaryProgress = 0;
        CanRetryDictionary = false;
        DictionaryMessage = $"Baixando dicionário {tag}…";

        var progress = new Progress<double>(value =>
            PostDictionary(version, () =>
            {
                if (IsDictionaryBusy)
                {
                    DictionaryProgress = Math.Clamp(value, 0d, 1d);
                }
            }));

        _ = Task.Run(async () =>
        {
            DictionaryInstallResult result;
            try
            {
                result = await _shell.Dictionaries
                    .InstallAsync(tag, progress, cts.Token)
                    .ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                result = new DictionaryInstallResult(false, exception.Message);
            }

            var cancelled = cts.IsCancellationRequested;
            cts.Dispose();
            PostDictionary(version, () =>
            {
                if (version == Volatile.Read(ref _dictionaryVersion))
                {
                    ApplyDictionaryResult(tag, cancelled, result);
                }
            });
        });
    }

    [RelayCommand]
    private void RetryDictionary()
    {
        if (_dictionaryProject is not null)
        {
            StartDictionaryInstall(_dictionaryProject);
        }
    }

    [RelayCommand]
    private void CancelDictionary() => _dictionaryCts?.Cancel();

    public void ImportDictionary(string tag, string dicPath, string affPath)
    {
        // A manual import wins over a download still in flight.
        InvalidateDictionaryOperation();
        var normalized = LanguageCatalog.Normalize(tag);
        DictionaryLanguageTag = normalized;

        var result = _shell.Dictionaries.Import(normalized, dicPath, affPath);
        IsDictionaryBusy = false;
        if (result.Success)
        {
            DictionaryProgress = 1;
            DictionaryMessage = $"Dicionário {normalized} instalado.";
            CanRetryDictionary = false;
        }
        else
        {
            DictionaryProgress = 0;
            DictionaryMessage = result.Error ?? $"Falha ao importar o dicionário {normalized}.";
            CanRetryDictionary = false;
        }
    }

    private void ApplyDictionaryResult(string tag, bool cancelled, DictionaryInstallResult result)
    {
        _dictionaryCts = null;
        IsDictionaryBusy = false;

        if (result.Success)
        {
            DictionaryProgress = 1;
            DictionaryMessage = $"Dicionário {tag} instalado.";
            CanRetryDictionary = false;
            return;
        }

        if (cancelled)
        {
            DictionaryMessage = "Download cancelado.";
            CanRetryDictionary = true;
            return;
        }

        DictionaryProgress = 0;
        DictionaryMessage = string.IsNullOrWhiteSpace(result.Error)
            ? $"Falha ao baixar o dicionário {tag}."
            : result.Error;
        CanRetryDictionary = true;
    }

    private void InvalidateDictionaryOperation()
    {
        Interlocked.Increment(ref _dictionaryVersion);
        var previous = _dictionaryCts;
        _dictionaryCts = null;
        previous?.Cancel();
        IsDictionaryBusy = false;
        DictionaryProgress = 0;
    }

    private void PostDictionary(int version, Action action)
    {
        if (version != Volatile.Read(ref _dictionaryVersion))
        {
            return;
        }

        if (_dictionaryContext is { } context)
        {
            context.Post(_ => action(), null);
        }
        else
        {
            action();
        }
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
