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
    }
}
