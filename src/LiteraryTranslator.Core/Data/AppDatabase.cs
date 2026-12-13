using LiteraryTranslator.Core.Services;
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

        // Additive migrations for databases created before the columns existed.
        EnsureColumn(connection, "projects", "tm_threshold", "REAL NOT NULL DEFAULT 0.70");
        EnsureColumn(connection, "projects", "glossary_threshold", "REAL NOT NULL DEFAULT 0.85");
        EnsureColumn(connection, "projects", "currency_symbol", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "projects", "last_chapter_id", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(connection, "projects", "last_segment_id", "INTEGER NOT NULL DEFAULT 0");
        if (EnsureColumn(connection, "segments", "paragraph", "INTEGER NOT NULL DEFAULT 0"))
        {
            // Old projects had no paragraph metadata: each existing segment becomes its own
            // paragraph, which is exact for paragraph-segmented chapters and a safe fallback for
            // sentence-segmented ones imported before this column existed.
            using var backfill = connection.CreateCommand();
            backfill.CommandText = "UPDATE segments SET paragraph = ordinal;";
            backfill.ExecuteNonQuery();
        }
        EnsureColumn(connection, "tm_units", "source_normalized", "TEXT NOT NULL DEFAULT ''");

        using (var index = connection.CreateCommand())
        {
            index.CommandText = "CREATE INDEX IF NOT EXISTS ix_tm_units_source_norm ON tm_units(project_id, source_normalized);";
            index.ExecuteNonQuery();
        }

        BackfillNormalizedSource(connection);

        // Every project owns (or links to) a dictionary and a translation memory (criteria 9/11).
        using (var resources = connection.CreateCommand())
        {
            resources.CommandText = """
                INSERT OR IGNORE INTO project_resources (project_id, kind, owner_project_id)
                SELECT id, 'glossary', id FROM projects;
                INSERT OR IGNORE INTO project_resources (project_id, kind, owner_project_id)
                SELECT id, 'tm', id FROM projects;
                """;
            resources.ExecuteNonQuery();
        }
    }

    private static void BackfillNormalizedSource(SqliteConnection connection)
    {
        var rows = new List<(long Id, string Source)>();
        using (var select = connection.CreateCommand())
        {
            select.CommandText = "SELECT id, source FROM tm_units WHERE source_normalized = '';";
            using var reader = select.ExecuteReader();
            while (reader.Read())
            {
                rows.Add((reader.GetInt64(0), reader.GetString(1)));
            }
        }

        if (rows.Count == 0)
        {
            return;
        }

        // A legacy row may not be in the external-content FTS; the AFTER UPDATE trigger would try
        // to 'delete' an entry that does not exist and corrupt the index. Backfill with it dropped.
        using (var drop = connection.CreateCommand())
        {
            drop.CommandText = "DROP TRIGGER IF EXISTS tm_units_au;";
            drop.ExecuteNonQuery();
        }

        try
        {
            using var update = connection.CreateCommand();
            update.CommandText = "UPDATE tm_units SET source_normalized = $normalized WHERE id = $id;";
            var normalized = update.Parameters.Add("$normalized", SqliteType.Text);
            var id = update.Parameters.Add("$id", SqliteType.Integer);
            foreach (var row in rows)
            {
                normalized.Value = TextSimilarity.Normalize(row.Source);
                id.Value = row.Id;
                update.ExecuteNonQuery();
            }
        }
        finally
        {
            using var recreate = connection.CreateCommand();
            recreate.CommandText = """
                CREATE TRIGGER IF NOT EXISTS tm_units_au AFTER UPDATE ON tm_units BEGIN
                    INSERT INTO tm_units_fts(tm_units_fts, rowid, source, target) VALUES('delete', old.id, old.source, old.target);
                    INSERT INTO tm_units_fts(rowid, source, target) VALUES (new.id, new.source, new.target);
                END;
                """;
            recreate.ExecuteNonQuery();
        }
    }

    private static bool EnsureColumn(SqliteConnection connection, string table, string column, string definition)
    {
        using (var check = connection.CreateCommand())
        {
            check.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name = '{column}';";
            if ((long)(check.ExecuteScalar() ?? 0L) > 0)
            {
                return false;
            }
        }

        using var alter = connection.CreateCommand();
        alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {definition};";
        alter.ExecuteNonQuery();
        return true;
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
            glossary_threshold REAL NOT NULL DEFAULT 0.85,
            currency_symbol TEXT NOT NULL DEFAULT '',
            last_chapter_id INTEGER NOT NULL DEFAULT 0,
            last_segment_id INTEGER NOT NULL DEFAULT 0,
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
            paragraph INTEGER NOT NULL DEFAULT 0,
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
            target TEXT NOT NULL,
            source_normalized TEXT NOT NULL DEFAULT ''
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

        CREATE TABLE IF NOT EXISTS project_resources (
            project_id INTEGER NOT NULL REFERENCES projects(id) ON DELETE CASCADE,
            kind TEXT NOT NULL,
            owner_project_id INTEGER NOT NULL REFERENCES projects(id) ON DELETE CASCADE,
            PRIMARY KEY (project_id, kind)
        );

        CREATE TABLE IF NOT EXISTS llm_providers (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            name TEXT NOT NULL UNIQUE,
            endpoint TEXT NOT NULL,
            model TEXT NOT NULL,
            is_active INTEGER NOT NULL DEFAULT 0,
            input_price_per_million REAL NOT NULL DEFAULT 0,
            output_price_per_million REAL NOT NULL DEFAULT 0
        );

        CREATE TABLE IF NOT EXISTS usage_records (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            project_id INTEGER NOT NULL REFERENCES projects(id) ON DELETE CASCADE,
            session_id TEXT NOT NULL,
            provider TEXT NOT NULL,
            model TEXT NOT NULL,
            prompt_tokens INTEGER NOT NULL,
            completion_tokens INTEGER NOT NULL,
            cached_tokens INTEGER NOT NULL DEFAULT 0,
            cost REAL NOT NULL DEFAULT 0,
            created_at TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS segment_notes (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            segment_id INTEGER NOT NULL REFERENCES segments(id) ON DELETE CASCADE,
            text TEXT NOT NULL,
            author TEXT NOT NULL DEFAULT '',
            created_at TEXT NOT NULL,
            resolved INTEGER NOT NULL DEFAULT 0
        );

        CREATE INDEX IF NOT EXISTS ix_segment_notes_segment ON segment_notes(segment_id, created_at DESC);
        """;
}
