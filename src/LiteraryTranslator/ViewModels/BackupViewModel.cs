using CommunityToolkit.Mvvm.ComponentModel;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using LiteraryTranslator.Services;

namespace LiteraryTranslator.ViewModels;

/// <summary>S5-8: backs up, restores and migrates the open project.</summary>
public partial class BackupViewModel : ObservableObject
{
    private readonly MainWindowViewModel _shell;
    private readonly BackupService _backups;
    private readonly ProjectSnapshotService _snapshots;
    private readonly LtrProjService _ltrProj;

    public BackupViewModel(MainWindowViewModel shell, Project project)
    {
        _shell = shell;
        Project = project;
        _snapshots = new ProjectSnapshotService(shell.Database);
        _backups = new BackupService(_snapshots);
        _ltrProj = new LtrProjService(_snapshots, new ResourceExportService(shell.TranslationMemory, shell.Glossary));
        _directory = shell.Settings.Get("backup_directory") is { Length: > 0 } saved
            ? saved
            : AppPaths.BackupDirectory;
    }

    public Project Project { get; }

    public MainWindowViewModel Shell => _shell;

    public string ProjectName => Project.Name;

    public string DefaultDirectory => AppPaths.BackupDirectory;

    [ObservableProperty]
    private string _directory = string.Empty;

    [ObservableProperty]
    private string _status = string.Empty;

    [ObservableProperty]
    private bool _hasError;

    [ObservableProperty]
    private bool _includeTmx = true;

    [ObservableProperty]
    private bool _includeTbx = true;

    partial void OnDirectoryChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _shell.Settings.Set("backup_directory", value);
        }
    }

    public void SetDirectory(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            return;
        }

        Directory = directory;
        Report(true, $"Pasta de backup: {directory}");
    }

    public bool ManualBackup()
    {
        _shell.FlushActiveEditor();
        var result = _backups.CreateManualBackup(Project.Id, Directory, DateTimeOffset.Now);
        Report(result.Success, result.Success ? "Backup criado." : result.Error!);
        return result.Success;
    }

    public bool RestoreFrom(string path)
    {
        var result = _snapshots.Import(path, _shell.Database);
        Report(result.Success, result.Success ? "Backup restaurado como um novo projeto." : result.Error!);
        return result.Success;
    }

    public bool ExportLtrProjTo(string path)
    {
        _shell.FlushActiveEditor();
        var result = _ltrProj.Export(Project, path, IncludeTmx, IncludeTbx);
        Report(result.Success, result.Success ? "Projeto exportado." : result.Error!);
        return result.Success;
    }

    public bool ImportLtrProjFrom(string path)
    {
        var result = _ltrProj.Import(path, _shell.Database);
        Report(result.Success, result.Success ? "Projeto importado." : result.Error!);
        return result.Success;
    }

    public void Fail(string message) => Report(false, message);

    private void Report(bool success, string message)
    {
        HasError = !success;
        Status = message;
    }
}
