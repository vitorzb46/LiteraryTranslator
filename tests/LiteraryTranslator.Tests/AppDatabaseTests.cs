using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using Microsoft.Data.Sqlite;
using Xunit;

namespace LiteraryTranslator.Tests;

public class AppDatabaseTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "lt-migrate-" + Guid.NewGuid().ToString("N") + ".db");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { string.Empty, "-wal", "-shm" })
        {
            var file = _path + suffix;
            if (File.Exists(file))
            {
                try
                {
                    File.Delete(file);
                }
                catch
                {
                    // best effort cleanup
                }
            }
        }
    }

    [Fact]
    public void EnsureCreated_AddsTmThresholdToAnExistingProjectTable()
    {
        var database = new AppDatabase(_path);

        using (var connection = database.Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE projects (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    name TEXT NOT NULL,
                    source_lang TEXT NOT NULL DEFAULT '',
                    target_lang TEXT NOT NULL DEFAULT '',
                    segmentation_mode TEXT NOT NULL DEFAULT 'paragraphs',
                    fixed_context TEXT NOT NULL DEFAULT '',
                    autosave_debounce_ms INTEGER NOT NULL DEFAULT 1500,
                    theme TEXT NOT NULL DEFAULT 'System',
                    created_at TEXT NOT NULL
                );
                """;
            command.ExecuteNonQuery();
        }

        database.EnsureCreated();

        var projects = new ProjectRepository(database);
        var project = new Project { Name = "Legado" };
        projects.Create(project);
        var loaded = projects.Get(project.Id);

        Assert.NotNull(loaded);
        Assert.Equal(0.70, loaded!.TmThreshold, 3);
        Assert.Equal(0.85, loaded.GlossaryThreshold, 3);
    }

    [Fact]
    public void EnsureCreated_BackfillsNormalizedTmSource()
    {
        var database = new AppDatabase(_path);

        using (var connection = database.Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE projects (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    name TEXT NOT NULL,
                    source_lang TEXT NOT NULL DEFAULT '',
                    target_lang TEXT NOT NULL DEFAULT '',
                    segmentation_mode TEXT NOT NULL DEFAULT 'paragraphs',
                    fixed_context TEXT NOT NULL DEFAULT '',
                    autosave_debounce_ms INTEGER NOT NULL DEFAULT 1500,
                    theme TEXT NOT NULL DEFAULT 'System',
                    created_at TEXT NOT NULL
                );
                CREATE TABLE tm_units (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    project_id INTEGER NOT NULL,
                    source TEXT NOT NULL,
                    target TEXT NOT NULL
                );
                INSERT INTO projects (name, created_at) VALUES ('P', '2026-01-01T00:00:00Z');
                INSERT INTO tm_units (project_id, source, target) VALUES (1, 'Hello   World!', 'Olá Mundo!');
                """;
            command.ExecuteNonQuery();
        }

        database.EnsureCreated();

        var tm = new TmRepository(database);
        var candidates = tm.Search(1, "hello world");

        var best = Assert.Single(candidates);
        Assert.Equal(1.0, best.Score);
        Assert.Equal("Olá Mundo!", best.Target);
    }

    [Fact]
    public void EnsureCreated_BackfillsProjectResourcesForExistingProjects()
    {
        var database = new AppDatabase(_path);

        using (var connection = database.Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE projects (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    name TEXT NOT NULL,
                    source_lang TEXT NOT NULL DEFAULT '',
                    target_lang TEXT NOT NULL DEFAULT '',
                    segmentation_mode TEXT NOT NULL DEFAULT 'paragraphs',
                    fixed_context TEXT NOT NULL DEFAULT '',
                    autosave_debounce_ms INTEGER NOT NULL DEFAULT 1500,
                    theme TEXT NOT NULL DEFAULT 'System',
                    created_at TEXT NOT NULL
                );
                INSERT INTO projects (name, created_at) VALUES ('P', '2026-01-01T00:00:00Z');
                """;
            command.ExecuteNonQuery();
        }

        database.EnsureCreated();

        var resources = new ProjectResourceRepository(database);
        Assert.Equal(1, resources.GetOwner(1, ProjectResourceRepository.Glossary));
        Assert.Equal(1, resources.GetOwner(1, ProjectResourceRepository.TranslationMemory));
    }
}
