using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class SnapshotBackupTests : IDisposable
{
    private readonly TestDatabase _test = new();
    private readonly Project _project;
    private readonly string _directory;

    public SnapshotBackupTests()
    {
        _project = new Project
        {
            Name = "Obra",
            SourceLanguage = "en",
            TargetLanguage = "pt-BR",
            FixedContext = "A novel."
        };
        new ProjectRepository(_test.Db).Create(_project);

        var chapters = new ChapterRepository(_test.Db);
        var chapter = new Chapter { ProjectId = _project.Id, Title = "Cap 1" };
        chapters.Create(chapter);
        new SegmentRepository(_test.Db).CreateMany(chapter.Id, new[]
        {
            new Segment { ChapterId = chapter.Id, Ordinal = 0, Source = "Hello.", Target = "Olá." }
        });

        new GlossaryRepository(_test.Db).Create(new GlossaryEntry
        {
            ProjectId = _project.Id,
            Source = "moor",
            Target = "charneco"
        });
        new TmRepository(_test.Db).Create(new TmUnit
        {
            ProjectId = _project.Id,
            Source = "Hello.",
            Target = "Olá."
        });

        _directory = Path.Combine(Path.GetTempPath(), "lt-snapshot-" + Guid.NewGuid().ToString("N"));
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
    public void Snapshot_CopiesTheProjectDataAndWritesSettings()
    {
        var databasePath = Path.Combine(_directory, "project.db");
        var settingsPath = Path.Combine(_directory, "settings.json");

        var result = new ProjectSnapshotService(_test.Db).CreateSnapshot(_project.Id, databasePath, settingsPath);

        Assert.True(result.Success);
        Assert.True(File.Exists(databasePath));
        Assert.True(File.Exists(settingsPath));

        var snapshot = new AppDatabase(databasePath);
        Assert.Equal("Obra", new ProjectRepository(snapshot).Get(_project.Id)!.Name);
        var chapters = new ChapterRepository(snapshot).GetByProject(_project.Id);
        Assert.Single(chapters);
        Assert.Single(new SegmentRepository(snapshot).GetByChapter(chapters[0].Id));
        Assert.Single(new GlossaryRepository(snapshot).GetByProject(_project.Id));
        Assert.Single(new TmRepository(snapshot).GetByProject(_project.Id));
        Assert.Contains("Obra", File.ReadAllText(settingsPath));
        Assert.Contains("A novel.", File.ReadAllText(settingsPath));
    }

    [Fact]
    public void ImportSnapshot_RestoresTheContentAsANewProject()
    {
        var source = new ProjectSnapshotService(_test.Db);
        var databasePath = Path.Combine(_directory, "source.db");
        var settingsPath = Path.Combine(_directory, "source.json");
        Assert.True(source.CreateSnapshot(_project.Id, databasePath, settingsPath).Success);

        var target = new AppDatabase(Path.Combine(_directory, "target.db"));
        target.EnsureCreated();
        var result = source.Import(databasePath, target);

        Assert.True(result.Success);
        Assert.True(result.ProjectId > 0);
        Assert.Equal("Obra", new ProjectRepository(target).Get(result.ProjectId)!.Name);
        var chapters = new ChapterRepository(target).GetByProject(result.ProjectId);
        Assert.Single(chapters);
        Assert.Single(new SegmentRepository(target).GetByChapter(chapters[0].Id));
        Assert.Single(new GlossaryRepository(target).GetByProject(result.ProjectId));
        Assert.Single(new TmRepository(target).GetByProject(result.ProjectId));
        Assert.Single(new ChapterRepository(_test.Db).GetByProject(_project.Id));
    }

    [Fact]
    public void ImportSnapshot_RejectsACorruptFile()
    {
        Directory.CreateDirectory(_directory);
        var bad = Path.Combine(_directory, "bad.db");
        File.WriteAllText(bad, "not a database");
        var target = new AppDatabase(Path.Combine(_directory, "target2.db"));
        target.EnsureCreated();

        var result = new ProjectSnapshotService(_test.Db).Import(bad, target);

        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }

    [Fact]
    public void DailyBackup_IsCreatedAtMostOncePerDay()
    {
        var service = new BackupService(new ProjectSnapshotService(_test.Db));
        var now = new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.FromHours(-3));

        Assert.True(service.EnsureDailyBackup(_project.Id, _directory, now).Success);
        var first = Directory.GetFiles(_directory, "*.db");
        Assert.Single(first);

        File.SetLastWriteTimeUtc(first[0], now.UtcDateTime);
        Assert.True(service.EnsureDailyBackup(_project.Id, _directory, now.AddHours(2)).Success);
        Assert.Single(Directory.GetFiles(_directory, "*.db"));

        Assert.True(service.EnsureDailyBackup(_project.Id, _directory, now.AddHours(25)).Success);
        Assert.Equal(2, Directory.GetFiles(_directory, "*.db").Length);
    }

    [Fact]
    public void ManualBackup_WritesDatabaseAndSettings()
    {
        var service = new BackupService(new ProjectSnapshotService(_test.Db));

        var result = service.CreateManualBackup(
            _project.Id,
            _directory,
            new DateTimeOffset(2026, 12, 7, 23, 2, 30, TimeSpan.FromHours(-3)));

        Assert.True(result.Success);
        Assert.Single(Directory.GetFiles(_directory, "*.db"));
        Assert.Single(Directory.GetFiles(_directory, "*.json"));
    }
}
