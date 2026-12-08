using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using LiteraryTranslator.ViewModels;
using Xunit;

namespace LiteraryTranslator.Tests;

public class BackupViewModelTests : IDisposable
{
    private readonly TestDatabase _test = new();
    private readonly MainWindowViewModel _shell;
    private readonly Project _project;
    private readonly string _directory;

    public BackupViewModelTests()
    {
        _shell = new MainWindowViewModel(_test.Db);
        _project = new Project { Name = "Obra", SourceLanguage = "en", TargetLanguage = "pt-BR" };
        _shell.Projects.Create(_project);

        var chapter = new Chapter { ProjectId = _project.Id, Title = "Cap 1" };
        _shell.Chapters.Create(chapter);
        _shell.Segments.CreateMany(chapter.Id, new[]
        {
            new Segment { ChapterId = chapter.Id, Ordinal = 0, Source = "Hello.", Target = "Olá." }
        });

        _directory = Path.Combine(Path.GetTempPath(), "lt-backup-vm-" + Guid.NewGuid().ToString("N"));
    }

    public void Dispose()
    {
        _test.Dispose();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    [Fact]
    public void ManualBackup_FlushesTheActiveEditor()
    {
        _shell.OpenProject(_project);
        var editor = Assert.IsType<EditorViewModel>(_shell.CurrentView);
        editor.TargetText = "Editado";

        var viewModel = new BackupViewModel(_shell, _project);
        viewModel.SetDirectory(_directory);
        Assert.True(viewModel.ManualBackup());

        var database = new AppDatabase(Directory.GetFiles(_directory, "*.db").Single());
        var chapter = new ChapterRepository(database).GetByProject(_project.Id).Single();
        var segment = new SegmentRepository(database).GetByChapter(chapter.Id).Single();
        Assert.Equal("Editado", segment.Target);
    }

    [Fact]
    public void SetDirectory_PersistsTheChoice()
    {
        var viewModel = new BackupViewModel(_shell, _project);

        viewModel.SetDirectory(_directory);

        Assert.Equal(_directory, viewModel.Directory);
        Assert.Equal(_directory, _shell.Settings.Get("backup_directory"));
    }

    [Fact]
    public void ManualBackup_WritesASnapshot()
    {
        var viewModel = new BackupViewModel(_shell, _project);
        viewModel.SetDirectory(_directory);

        Assert.True(viewModel.ManualBackup());
        Assert.Single(Directory.GetFiles(_directory, "*.db"));
        Assert.False(viewModel.HasError);
    }

    [Fact]
    public void ExportAndImportLtrProj_RoundTrips()
    {
        var viewModel = new BackupViewModel(_shell, _project);
        var path = Path.Combine(_directory, "obra.ltrproj");

        Assert.True(viewModel.ExportLtrProjTo(path));
        Assert.True(File.Exists(path));
        Assert.True(viewModel.ImportLtrProjFrom(path));
        Assert.Equal(2, _shell.Projects.GetAll().Count);

        var imported = _shell.Projects.GetAll().Single(project => project.Id != _project.Id);
        Assert.Equal("Obra", imported.Name);
        var chapter = _shell.Chapters.GetByProject(imported.Id).Single();
        Assert.Equal("Olá.", _shell.Segments.GetByChapter(chapter.Id).Single().Target);
    }

    [Fact]
    public void Restore_ImportsTheSnapshot()
    {
        Directory.CreateDirectory(_directory);
        var database = Path.Combine(_directory, "snapshot.db");
        var settings = Path.Combine(_directory, "snapshot.json");
        Assert.True(new ProjectSnapshotService(_test.Db).CreateSnapshot(_project.Id, database, settings).Success);

        var viewModel = new BackupViewModel(_shell, _project);

        Assert.True(viewModel.RestoreFrom(database));
        Assert.Equal(2, _shell.Projects.GetAll().Count);

        var imported = _shell.Projects.GetAll().Single(project => project.Id != _project.Id);
        Assert.Equal("Obra", imported.Name);
        var chapter = Assert.Single(_shell.Chapters.GetByProject(imported.Id));
        Assert.Equal("Olá.", _shell.Segments.GetByChapter(chapter.Id).Single().Target);
    }
}
