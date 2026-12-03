using Microsoft.Data.Sqlite;

namespace LiteraryTranslator.Core.Data;

/// <summary>
/// Owns the SQLite file and applies the pragmas the autosave guarantee depends on.
/// WAL is persisted in the file; synchronous and busy_timeout are per connection,
/// so they are re-applied on every open.
/// </summary>
public sealed class AppDatabase
{
    public string Path { get; }

    public AppDatabase(string path)
    {
        Path = path;
        var directory = System.IO.Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    public SqliteConnection Open()
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = true
        };

        var connection = new SqliteConnection(builder.ToString());
        connection.Open();
        ApplyPragmas(connection);
        return connection;
    }

    public static void ApplyPragmas(SqliteConnection connection)
    {
        using (var journal = connection.CreateCommand())
        {
            journal.CommandText = "PRAGMA journal_mode=WAL;";
            journal.ExecuteNonQuery();
        }

        using (var settings = connection.CreateCommand())
        {
            settings.CommandText = "PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=5000; PRAGMA foreign_keys=ON;";
            settings.ExecuteNonQuery();
        }
    }

    public void EnsureCreated()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = Schema;
        command.ExecuteNonQuery();

        // Additive migration for databases created before the column existed.
        EnsureColumn(connection, "projects", "tm_threshold", "REAL NOT NULL DEFAULT 0.70");
    }

    private static void EnsureColumn(SqliteConnection connection, string table, string column, string definition)
    {
        using (var check = connection.CreateCommand())
        {
            check.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name = '{column}';";
            if ((long)(check.ExecuteScalar() ?? 0L) > 0)
            {
                return;
            }
        }

        using var alter = connection.CreateCommand();
        alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {definition};";
        alter.ExecuteNonQuery();
    }

    public const string Schema = """
        CREATE TABLE IF NOT EXISTS projects (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            name TEXT NOT NULL,
            source_lang TEXT NOT NULL DEFAULT '',
            target_lang TEXT NOT NULL DEFAULT '',
            segmentation_mode TEXT NOT NULL DEFAULT 'paragraphs',
            fixed_context TEXT NOT NULL DEFAULT '',
            autosave_debounce_ms INTEGER NOT NULL DEFAULT 1500,
            theme TEXT NOT NULL DEFAULT 'System',
            tm_threshold REAL NOT NULL DEFAULT 0.70,
            created_at TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS chapters (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            project_id INTEGER NOT NULL REFERENCES projects(id) ON DELETE CASCADE,
            title TEXT NOT NULL,
            created_at TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS segments (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            chapter_id INTEGER NOT NULL REFERENCES chapters(id) ON DELETE CASCADE,
            ordinal INTEGER NOT NULL,
            source TEXT NOT NULL DEFAULT '',
            target TEXT NOT NULL DEFAULT '',
            status TEXT NOT NULL DEFAULT 'empty',
            updated_at TEXT NULL
        );

        CREATE INDEX IF NOT EXISTS ix_chapters_project ON chapters(project_id);
        CREATE INDEX IF NOT EXISTS ix_segments_chapter ON segments(chapter_id, ordinal);

        CREATE TABLE IF NOT EXISTS glossary_entries (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            project_id INTEGER NOT NULL REFERENCES projects(id) ON DELETE CASCADE,
            source TEXT NOT NULL,
            target TEXT NOT NULL,
            note TEXT NOT NULL DEFAULT ''
        );

        CREATE TABLE IF NOT EXISTS tm_units (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            project_id INTEGER NOT NULL REFERENCES projects(id) ON DELETE CASCADE,
            source TEXT NOT NULL,
            target TEXT NOT NULL
        );

        CREATE VIRTUAL TABLE IF NOT EXISTS tm_units_fts USING fts5(
            source,
            target,
            content='tm_units',
            content_rowid='id',
            tokenize='trigram'
        );

        CREATE TRIGGER IF NOT EXISTS tm_units_ai AFTER INSERT ON tm_units BEGIN
            INSERT INTO tm_units_fts(rowid, source, target) VALUES (new.id, new.source, new.target);
        END;

        CREATE TRIGGER IF NOT EXISTS tm_units_ad AFTER DELETE ON tm_units BEGIN
            INSERT INTO tm_units_fts(tm_units_fts, rowid, source, target) VALUES('delete', old.id, old.source, old.target);
        END;

        CREATE TRIGGER IF NOT EXISTS tm_units_au AFTER UPDATE ON tm_units BEGIN
            INSERT INTO tm_units_fts(tm_units_fts, rowid, source, target) VALUES('delete', old.id, old.source, old.target);
            INSERT INTO tm_units_fts(rowid, source, target) VALUES (new.id, new.source, new.target);
        END;

        CREATE TABLE IF NOT EXISTS app_settings (
            key TEXT PRIMARY KEY,
            value TEXT NOT NULL
        );
        """;
}
