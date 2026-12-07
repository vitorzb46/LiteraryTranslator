using System.Text.Json;
using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using Microsoft.Data.Sqlite;

namespace LiteraryTranslator.Core.Services;

public sealed record SnapshotImportResult(bool Success, long ProjectId, string? Error);

public sealed record ProjectSettingsDocument(
    long Id,
    string Name,
    string SourceLanguage,
    string TargetLanguage,
    string Segmentation,
    string FixedContext,
    string Theme,
    int AutoSaveDebounceMs,
    double TmThreshold,
    double GlossaryThreshold,
    DateTimeOffset CreatedAt);

/// <summary>
/// S5-4: builds a self-contained per-project SQLite snapshot (the project, its chapters/segments,
/// the dictionary and TM it sees, and its resources) plus a settings.json.
/// </summary>
public sealed class ProjectSnapshotService
{
    private readonly AppDatabase _source;

    public ProjectSnapshotService(AppDatabase source) => _source = source;

    public ExportResult CreateSnapshot(long projectId, string databasePath, string settingsPath)
    {
        try
        {
            var project = new ProjectRepository(_source).Get(projectId);
            if (project is null)
            {
                return ExportResult.Fail("Projeto não encontrado.");
            }

            CheckpointSource();

            var destination = new AppDatabase(databasePath);
            destination.EnsureCreated();

            using (var connection = destination.Open())
            {
                AttachSource(connection);
                try
                {
                    using var transaction = connection.BeginTransaction();
                    CopyProject(connection, transaction, project);
                    transaction.Commit();
                }
                finally
                {
                    DetachSource(connection);
                }
            }

            CheckpointSnapshot(databasePath);

            var settingsDirectory = Path.GetDirectoryName(settingsPath);
            if (!string.IsNullOrEmpty(settingsDirectory))
            {
                Directory.CreateDirectory(settingsDirectory);
            }

            var document = new ProjectSettingsDocument(
                project.Id,
                project.Name,
                project.SourceLanguage,
                project.TargetLanguage,
                project.Segmentation == SegmentationMode.Sentences ? "sentences" : "paragraphs",
                project.FixedContext,
                project.Theme,
                project.AutoSaveDebounceMs,
                project.TmThreshold,
                project.GlossaryThreshold,
                project.CreatedAt);

            File.WriteAllText(
                settingsPath,
                JsonSerializer.Serialize(document, new JsonSerializerOptions { WriteIndented = true }));
            return ExportResult.Ok();
        }
        catch (Exception exception)
        {
            return ExportResult.Fail($"Falha ao criar o snapshot: {exception.Message}");
        }
    }

    public bool TryValidate(string databasePath, out string? error)
    {
        try
        {
            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false
            };

            using var connection = new SqliteConnection(builder.ToString());
            connection.Open();

            using (var check = connection.CreateCommand())
            {
                check.CommandText = "PRAGMA integrity_check;";
                if ((check.ExecuteScalar() as string) != "ok")
                {
                    error = "O banco não passou no PRAGMA integrity_check.";
                    return false;
                }
            }

            using (var table = connection.CreateCommand())
            {
                table.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name = 'projects';";
                if (table.ExecuteScalar() is not string)
                {
                    error = "O banco não contém a tabela de projetos.";
                    return false;
                }
            }

            error = null;
            return true;
        }
        catch (Exception exception)
        {
            error = exception.Message;
            return false;
        }
    }

    /// <summary>
    /// S5-9/12: validates the snapshot and imports it as a new project in the target database,
    /// remapping chapter/segment ids and keeping the original database untouched.
    /// </summary>
    public SnapshotImportResult Import(string snapshotPath, AppDatabase target)
    {
        if (!TryValidate(snapshotPath, out var error))
        {
            return new SnapshotImportResult(false, 0, error);
        }

        try
        {
            using var connection = target.Open();
            var escaped = snapshotPath.Replace("'", "''");
            using (var attach = connection.CreateCommand())
            {
                attach.CommandText = $"ATTACH DATABASE '{escaped}' AS src;";
                attach.ExecuteNonQuery();
            }

            try
            {
                using var transaction = connection.BeginTransaction();
                var project = ReadSnapshotProject(connection, transaction);
                var newId = InsertProject(connection, transaction, project);
                CopyChapters(connection, transaction, newId);
                CopyEntries(connection, transaction, newId);
                CopyUsage(connection, transaction, newId);

                using (var resources = connection.CreateCommand())
                {
                    resources.Transaction = transaction;
                    resources.CommandText = """
                        INSERT INTO project_resources (project_id, kind, owner_project_id)
                        VALUES ($id, 'glossary', $id), ($id, 'tm', $id);
                        """;
                    resources.Parameters.AddWithValue("$id", newId);
                    resources.ExecuteNonQuery();
                }

                transaction.Commit();
                return new SnapshotImportResult(true, newId, null);
            }
            finally
            {
                DetachSource(connection);
            }
        }
        catch (Exception exception)
        {
            return new SnapshotImportResult(false, 0, exception.Message);
        }
    }

    private static void CheckpointSnapshot(string databasePath)
    {
        var database = new AppDatabase(databasePath);
        using (var connection = database.Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
            command.ExecuteNonQuery();
        }

        // The snapshot must be a single self-contained file for the zip/backup.
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "-wal", "-shm" })
        {
            var sidecar = databasePath + suffix;
            if (File.Exists(sidecar))
            {
                File.Delete(sidecar);
            }
        }
    }

    private void CheckpointSource()
    {
        using var connection = _source.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
        command.ExecuteNonQuery();
    }

    private void AttachSource(SqliteConnection connection)
    {
        var escaped = _source.Path.Replace("'", "''");
        using var command = connection.CreateCommand();
        command.CommandText = $"ATTACH DATABASE '{escaped}' AS src;";
        command.ExecuteNonQuery();
    }

    private sealed record SnapshotProject(
        string Name,
        string SourceLanguage,
        string TargetLanguage,
        string Segmentation,
        string FixedContext,
        int AutoSaveDebounceMs,
        string Theme,
        double TmThreshold,
        double GlossaryThreshold,
        string CreatedAt);

    private static SnapshotProject ReadSnapshotProject(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT name, source_lang, target_lang, segmentation_mode, fixed_context,
                   autosave_debounce_ms, theme, tm_threshold, glossary_threshold, created_at
            FROM src.projects LIMIT 1;
            """;
        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            throw new InvalidOperationException("O snapshot não contém um projeto.");
        }

        return new SnapshotProject(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            reader.GetString(4),
            reader.GetInt32(5),
            reader.GetString(6),
            reader.GetDouble(7),
            reader.GetDouble(8),
            reader.GetString(9));
    }

    private static long InsertProject(SqliteConnection connection, SqliteTransaction transaction, SnapshotProject project)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO projects
                (name, source_lang, target_lang, segmentation_mode, fixed_context,
                 autosave_debounce_ms, theme, tm_threshold, glossary_threshold, created_at)
            VALUES ($name, $src, $tgt, $seg, $ctx, $deb, $theme, $tm, $glossary, $created);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$name", project.Name);
        command.Parameters.AddWithValue("$src", project.SourceLanguage);
        command.Parameters.AddWithValue("$tgt", project.TargetLanguage);
        command.Parameters.AddWithValue("$seg", project.Segmentation);
        command.Parameters.AddWithValue("$ctx", project.FixedContext);
        command.Parameters.AddWithValue("$deb", project.AutoSaveDebounceMs);
        command.Parameters.AddWithValue("$theme", project.Theme);
        command.Parameters.AddWithValue("$tm", project.TmThreshold);
        command.Parameters.AddWithValue("$glossary", project.GlossaryThreshold);
        command.Parameters.AddWithValue("$created", project.CreatedAt);
        return (long)(command.ExecuteScalar() ?? 0L);
    }

    private static void CopyChapters(SqliteConnection connection, SqliteTransaction transaction, long newProjectId)
    {
        var chapters = new List<(long Id, string Title, string CreatedAt)>();
        using (var read = connection.CreateCommand())
        {
            read.Transaction = transaction;
            read.CommandText = "SELECT id, title, created_at FROM src.chapters ORDER BY id;";
            using var reader = read.ExecuteReader();
            while (reader.Read())
            {
                chapters.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2)));
            }
        }

        foreach (var (oldId, title, createdAt) in chapters)
        {
            long newChapterId;
            using (var insert = connection.CreateCommand())
            {
                insert.Transaction = transaction;
                insert.CommandText = """
                    INSERT INTO chapters (project_id, title, created_at)
                    VALUES ($project, $title, $created);
                    SELECT last_insert_rowid();
                    """;
                insert.Parameters.AddWithValue("$project", newProjectId);
                insert.Parameters.AddWithValue("$title", title);
                insert.Parameters.AddWithValue("$created", createdAt);
                newChapterId = (long)(insert.ExecuteScalar() ?? 0L);
            }

            using var segments = connection.CreateCommand();
            segments.Transaction = transaction;
            segments.CommandText = """
                INSERT INTO segments (chapter_id, ordinal, source, target, status, updated_at)
                SELECT $new, ordinal, source, target, status, updated_at
                FROM src.segments WHERE chapter_id = $old;
                """;
            segments.Parameters.AddWithValue("$new", newChapterId);
            segments.Parameters.AddWithValue("$old", oldId);
            segments.ExecuteNonQuery();
        }
    }

    private static void CopyEntries(SqliteConnection connection, SqliteTransaction transaction, long newProjectId)
    {
        using (var glossary = connection.CreateCommand())
        {
            glossary.Transaction = transaction;
            glossary.CommandText = """
                INSERT INTO glossary_entries (project_id, source, target, note)
                SELECT $id, source, target, note FROM src.glossary_entries;
                """;
            glossary.Parameters.AddWithValue("$id", newProjectId);
            glossary.ExecuteNonQuery();
        }

        using var tm = connection.CreateCommand();
        tm.Transaction = transaction;
        tm.CommandText = """
            INSERT INTO tm_units (project_id, source, target, source_normalized)
            SELECT $id, source, target, source_normalized FROM src.tm_units;
            """;
        tm.Parameters.AddWithValue("$id", newProjectId);
        tm.ExecuteNonQuery();
    }

    private static void CopyUsage(SqliteConnection connection, SqliteTransaction transaction, long newProjectId)
    {
        using var usage = connection.CreateCommand();
        usage.Transaction = transaction;
        usage.CommandText = """
            INSERT INTO usage_records
                (project_id, session_id, provider, model, prompt_tokens, completion_tokens,
                 cached_tokens, cost, created_at)
            SELECT $id, session_id, provider, model, prompt_tokens, completion_tokens,
                   cached_tokens, cost, created_at
            FROM src.usage_records;
            """;
        usage.Parameters.AddWithValue("$id", newProjectId);
        usage.ExecuteNonQuery();
    }

    private static void DetachSource(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "DETACH DATABASE src;";
        command.ExecuteNonQuery();
    }

    private static void CopyProject(SqliteConnection connection, SqliteTransaction transaction, Project project)
    {
        Exec(connection, transaction, """
            INSERT INTO projects
                (id, name, source_lang, target_lang, segmentation_mode, fixed_context,
                 autosave_debounce_ms, theme, tm_threshold, glossary_threshold, created_at)
            SELECT id, name, source_lang, target_lang, segmentation_mode, fixed_context,
                   autosave_debounce_ms, theme, tm_threshold, glossary_threshold, created_at
            FROM src.projects WHERE id = $id;
            """, project.Id);

        Exec(connection, transaction, """
            INSERT INTO chapters (id, project_id, title, created_at)
            SELECT id, project_id, title, created_at FROM src.chapters WHERE project_id = $id;
            """, project.Id);

        Exec(connection, transaction, """
            INSERT INTO segments (id, chapter_id, ordinal, source, target, status, updated_at)
            SELECT s.id, s.chapter_id, s.ordinal, s.source, s.target, s.status, s.updated_at
            FROM src.segments s
            JOIN src.chapters c ON c.id = s.chapter_id
            WHERE c.project_id = $id;
            """, project.Id);

        var glossaryOwner = Owner(connection, transaction, project.Id, ProjectResourceRepository.Glossary);
        var tmOwner = Owner(connection, transaction, project.Id, ProjectResourceRepository.TranslationMemory);

        Exec(connection, transaction, """
            INSERT INTO glossary_entries (id, project_id, source, target, note)
            SELECT id, $id, source, target, note FROM src.glossary_entries WHERE project_id = $owner;
            """, project.Id, glossaryOwner);

        Exec(connection, transaction, """
            INSERT INTO tm_units (id, project_id, source, target, source_normalized)
            SELECT id, $id, source, target, source_normalized FROM src.tm_units WHERE project_id = $owner;
            """, project.Id, tmOwner);

        Exec(connection, transaction, """
            INSERT INTO project_resources (project_id, kind, owner_project_id)
            VALUES ($id, 'glossary', $id), ($id, 'tm', $id);
            """, project.Id);

        Exec(connection, transaction, """
            INSERT INTO usage_records
                (id, project_id, session_id, provider, model, prompt_tokens, completion_tokens,
                 cached_tokens, cost, created_at)
            SELECT id, $id, session_id, provider, model, prompt_tokens, completion_tokens,
                   cached_tokens, cost, created_at
            FROM src.usage_records WHERE project_id = $id;
            """, project.Id);
    }

    private static long Owner(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long projectId,
        string kind)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT owner_project_id FROM src.project_resources WHERE project_id = $id AND kind = $kind;";
        command.Parameters.AddWithValue("$id", projectId);
        command.Parameters.AddWithValue("$kind", kind);
        return command.ExecuteScalar() is long owner ? owner : projectId;
    }

    private static void Exec(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string sql,
        long projectId,
        long? owner = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.Parameters.AddWithValue("$id", projectId);
        if (owner is not null)
        {
            command.Parameters.AddWithValue("$owner", owner.Value);
        }

        command.ExecuteNonQuery();
    }
}
