using System.IO.Compression;
using System.Text.Json;
using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class SnapshotBackupTests : IDisposable
{
    private readonly TestDatabase _test = new();
    private readonly Project _project;
    private readonly Segment _segment;
    private readonly string _directory;

    public SnapshotBackupTests()
    {
        _project = new Project
        {
            Name = "Obra",
            SourceLanguage = "en",
            TargetLanguage = "pt-BR",
            FixedContext = "A novel.",
            CurrencySymbol = "R$"
        };
        new ProjectRepository(_test.Db).Create(_project);

        var chapters = new ChapterRepository(_test.Db);
        var chapter = new Chapter { ProjectId = _project.Id, Title = "Cap 1" };
        chapters.Create(chapter);
        _segment = new Segment { Source = "Hello.", Target = "Olá.", Status = SegmentStatus.Approved };
        new SegmentRepository(_test.Db).CreateMany(chapter.Id, new[] { _segment });
        new SegmentNoteRepository(_test.Db).Create(new SegmentNote
        {
            SegmentId = _segment.Id,
            Text = "nota de teste",
            Author = "A",
            CreatedAt = DateTimeOffset.UtcNow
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
        Assert.Single(new SegmentNoteRepository(snapshot).GetBySegment(_segment.Id));

        using var settings = JsonDocument.Parse(File.ReadAllText(settingsPath));
        var root = settings.RootElement;
        Assert.Equal("Obra", root.GetProperty("Name").GetString());
        Assert.Equal("en", root.GetProperty("SourceLanguage").GetString());
        Assert.Equal("pt-BR", root.GetProperty("TargetLanguage").GetString());
        Assert.Equal("A novel.", root.GetProperty("FixedContext").GetString());
        Assert.Equal("paragraphs", root.GetProperty("Segmentation").GetString());
        Assert.Equal(0.70, root.GetProperty("TmThreshold").GetDouble(), 3);
        Assert.Equal(0.85, root.GetProperty("GlossaryThreshold").GetDouble(), 3);
        Assert.Equal("R$", root.GetProperty("CurrencySymbol").GetString());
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
        var restored = new ProjectRepository(target).Get(result.ProjectId)!;
        Assert.Equal("Obra", restored.Name);
        Assert.Equal("R$", restored.CurrencySymbol);
        var chapters = new ChapterRepository(target).GetByProject(result.ProjectId);
        Assert.Single(chapters);
        Assert.Single(new SegmentRepository(target).GetByChapter(chapters[0].Id));
        Assert.Single(new GlossaryRepository(target).GetByProject(result.ProjectId));
        Assert.Single(new TmRepository(target).GetByProject(result.ProjectId));
        var importedSegments = new SegmentRepository(target).GetByChapter(chapters[0].Id);
        Assert.Single(new SegmentNoteRepository(target).GetBySegment(importedSegments[0].Id));
        Assert.Equal("Hello.", importedSegments[0].Source);
        Assert.Equal("Olá.", importedSegments[0].Target);
        Assert.Equal(SegmentStatus.Approved, importedSegments[0].Status);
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
    public void LtrProj_RoundTripsAsANewProject()
    {
        var snapshots = new ProjectSnapshotService(_test.Db);
        var export = new ResourceExportService(new TmRepository(_test.Db), new GlossaryRepository(_test.Db));
        var ltrProj = new LtrProjService(snapshots, export);
        var path = Path.Combine(_directory, "obra.ltrproj");

        var result = ltrProj.Export(_project, path, includeTmx: true, includeTbx: true);
        Assert.True(result.Success, result.Error);
        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));

        using (var archive = ZipFile.OpenRead(path))
        {
            Assert.Contains(archive.Entries, entry => entry.FullName == "project.db");
            Assert.Contains(archive.Entries, entry => entry.FullName == "settings.json");
            Assert.Contains(archive.Entries, entry => entry.FullName == "project.tmx");
            Assert.Contains(archive.Entries, entry => entry.FullName == "glossary.tbx");
        }

        var target = new AppDatabase(Path.Combine(_directory, "target3.db"));
        target.EnsureCreated();
        var imported = ltrProj.Import(path, target);

        Assert.True(imported.Success);
        var importedProject = new ProjectRepository(target).Get(imported.ProjectId)!;
        Assert.Equal("Obra", importedProject.Name);
        Assert.Equal("R$", importedProject.CurrencySymbol);
        Assert.Single(new ChapterRepository(target).GetByProject(imported.ProjectId));
        Assert.Single(new GlossaryRepository(target).GetByProject(imported.ProjectId));
        Assert.Single(new TmRepository(target).GetByProject(imported.ProjectId));
        var importedChapters = new ChapterRepository(target).GetByProject(imported.ProjectId);
        var importedSegments = new SegmentRepository(target).GetByChapter(importedChapters[0].Id);
        Assert.Single(new SegmentNoteRepository(target).GetBySegment(importedSegments[0].Id));
        Assert.Equal("charneco", new GlossaryRepository(target).GetByProject(imported.ProjectId).Single().Target);
        Assert.Equal("Olá.", importedSegments[0].Target);
        Assert.Equal("Olá.", new TmRepository(target).GetByProject(imported.ProjectId).Single().Target);
    }

    [Fact]
    public void LtrProj_Import_RejectsMissingProjectDb()
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "broken.ltrproj");
        using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            archive.CreateEntry("settings.json");
        }

        var target = new AppDatabase(Path.Combine(_directory, "target4.db"));
        target.EnsureCreated();
        var service = new LtrProjService(
            new ProjectSnapshotService(_test.Db),
            new ResourceExportService(new TmRepository(_test.Db), new GlossaryRepository(_test.Db)));

        var result = service.Import(path, target);

        Assert.False(result.Success);
        Assert.Contains("project.db", result.Error);
    }

    [Fact]
    public void Snapshot_FollowsAChainedResourceOwner()
    {
        var a = new Project { Name = "A" };
        var b = new Project { Name = "B" };
        var c = new Project { Name = "C" };
        var projects = new ProjectRepository(_test.Db);
        projects.Create(a);
        projects.Create(b);
        projects.Create(c);

        new GlossaryRepository(_test.Db).Create(new GlossaryEntry
        {
            ProjectId = a.Id,
            Source = "moor",
            Target = "charneco"
        });
        new TmRepository(_test.Db).Create(new TmUnit
        {
            ProjectId = a.Id,
            Source = "Hello.",
            Target = "Olá."
        });

        var resources = new ProjectResourceRepository(_test.Db);
        resources.Ensure(b.Id, ProjectResourceRepository.Glossary, a.Id);
        resources.Ensure(b.Id, ProjectResourceRepository.TranslationMemory, a.Id);
        resources.Ensure(c.Id, ProjectResourceRepository.Glossary, b.Id);
        resources.Ensure(c.Id, ProjectResourceRepository.TranslationMemory, b.Id);

        var databasePath = Path.Combine(_directory, "chain.db");
        var settingsPath = Path.Combine(_directory, "chain.json");
        var result = new ProjectSnapshotService(_test.Db).CreateSnapshot(c.Id, databasePath, settingsPath);

        Assert.True(result.Success);
        var snapshot = new AppDatabase(databasePath);
        Assert.Single(new GlossaryRepository(snapshot).GetByProject(c.Id));
        Assert.Single(new TmRepository(snapshot).GetByProject(c.Id));
    }

    [Fact]
    public void Import_RejectsADatabaseWithMoreThanOneProject()
    {
        new ProjectRepository(_test.Db).Create(new Project { Name = "Outra" });
        var target = new AppDatabase(Path.Combine(_directory, "target5.db"));
        target.EnsureCreated();

        var result = new ProjectSnapshotService(_test.Db).Import(_test.Db.Path, target);

        Assert.False(result.Success);
        Assert.Contains("um projeto", result.Error!);
        Assert.Empty(new ProjectRepository(target).GetAll());
    }

    [Fact]
    public void ManualBackup_WithAnInvalidDirectory_ReturnsAnError()
    {
        var service = new BackupService(new ProjectSnapshotService(_test.Db));

        var result = service.CreateManualBackup(_project.Id, string.Empty, DateTimeOffset.Now);

        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }

    [Fact]
    public void Snapshot_LeavesNoTempFiles()
    {
        var database = Path.Combine(_directory, "project.db");
        var settings = Path.Combine(_directory, "settings.json");

        Assert.True(new ProjectSnapshotService(_test.Db).CreateSnapshot(_project.Id, database, settings).Success);

        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
        Assert.True(File.Exists(database));
        Assert.True(File.Exists(settings));
    }

    [Fact]
    public void DailyBackup_ReplacesACorruptFile()
    {
        Directory.CreateDirectory(_directory);
        var now = new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.FromHours(-3));
        var today = Path.Combine(_directory, $"project-{_project.Id}-{now:yyyyMMdd}.db");
        File.WriteAllText(today, "não é um banco");

        var snapshots = new ProjectSnapshotService(_test.Db);
        var backup = new BackupService(snapshots);

        Assert.True(backup.EnsureDailyBackup(_project.Id, _directory, now).Success);
        Assert.True(snapshots.TryValidate(today, out _));
    }

    [Fact]
    public void LtrProj_Import_RejectsInvalidSettings()
    {
        Directory.CreateDirectory(_directory);
        var bundle = Path.Combine(_directory, "bundle");
        Directory.CreateDirectory(bundle);
        var database = Path.Combine(bundle, "project.db");
        var settings = Path.Combine(bundle, "settings.json");
        Assert.True(new ProjectSnapshotService(_test.Db).CreateSnapshot(_project.Id, database, settings).Success);
        File.WriteAllText(settings, "not json");
        var path = Path.Combine(_directory, "invalid-settings.ltrproj");
        ZipFile.CreateFromDirectory(bundle, path);

        var target = new AppDatabase(Path.Combine(_directory, "target-invalid.db"));
        target.EnsureCreated();
        var service = new LtrProjService(
            new ProjectSnapshotService(_test.Db),
            new ResourceExportService(new TmRepository(_test.Db), new GlossaryRepository(_test.Db)));

        var result = service.Import(path, target);

        Assert.False(result.Success);
        Assert.Contains("settings.json", result.Error);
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
