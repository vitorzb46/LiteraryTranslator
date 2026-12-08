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
    string CurrencySymbol,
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

            var databaseTemp = databasePath + ".tmp";
            var settingsTemp = settingsPath + ".tmp";
            try
            {
                var destination = new AppDatabase(databaseTemp);
                destination.EnsureCreated();

                using (var connection = destination.Open())
                {
                    AttachSource(connection);
                    try
                    {
                        var resources = new ProjectResourceRepository(_source);
                        var glossaryOwner = resources.GetOwner(projectId, ProjectResourceRepository.Glossary);
                        var tmOwner = resources.GetOwner(projectId, ProjectResourceRepository.TranslationMemory);

                        using var transaction = connection.BeginTransaction();
                        CopyProject(connection, transaction, project, glossaryOwner, tmOwner);
                        transaction.Commit();
                    }
                    finally
                    {
                        DetachSource(connection);
                    }
                }

                CheckpointSnapshot(databaseTemp);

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
                    project.CurrencySymbol,
                    project.CreatedAt);

                File.WriteAllText(
                    settingsTemp,
                    JsonSerializer.Serialize(document, new JsonSerializerOptions { WriteIndented = true }));

                File.Move(databaseTemp, databasePath, overwrite: true);
                File.Move(settingsTemp, settingsPath, overwrite: true);
                return ExportResult.Ok();
            }
            finally
            {
                TryDelete(databaseTemp);
                TryDelete(settingsTemp);
            }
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
                using (var count = connection.CreateCommand())
                {
                    count.Transaction = transaction;
                    count.CommandText = "SELECT COUNT(*) FROM src.projects;";
                    if ((long)(count.ExecuteScalar() ?? 0L) != 1)
                    {
                        return new SnapshotImportResult(
                            false,
                            0,
                            "O banco precisa conter exatamente um projeto para ser restaurado.");
                    }
                }

                var project = ReadSnapshotProject(connection, transaction);
                var newId = InsertProject(connection, transaction, project);
                CopyChapters(connection, transaction, newId, project.Id);
                CopyEntries(connection, transaction, newId, project.Id);
                CopyUsage(connection, transaction, newId, project.Id);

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
            var busy = Convert.ToInt64(command.ExecuteScalar() ?? 0L);
            if (busy != 0)
            {
                throw new InvalidOperationException("O checkpoint do WAL está ocupado.");
            }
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
        long Id,
        string Name,
        string SourceLanguage,
        string TargetLanguage,
        string Segmentation,
        string FixedContext,
        int AutoSaveDebounceMs,
        string Theme,
        double TmThreshold,
        double GlossaryThreshold,
        string CurrencySymbol,
        string CreatedAt);

    private static SnapshotProject ReadSnapshotProject(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT id, name, source_lang, target_lang, segmentation_mode, fixed_context,
                   autosave_debounce_ms, theme, tm_threshold, glossary_threshold, currency_symbol, created_at
            FROM src.projects LIMIT 1;
            """;
        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            throw new InvalidOperationException("O snapshot não contém um projeto.");
        }

        return new SnapshotProject(
            reader.GetInt64(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            reader.GetString(4),
            reader.GetString(5),
            reader.GetInt32(6),
            reader.GetString(7),
            reader.GetDouble(8),
            reader.GetDouble(9),
            reader.GetString(10),
            reader.GetString(11));
    }

    private static long InsertProject(SqliteConnection connection, SqliteTransaction transaction, SnapshotProject project)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO projects
                (name, source_lang, target_lang, segmentation_mode, fixed_context,
                 autosave_debounce_ms, theme, tm_threshold, glossary_threshold, currency_symbol, created_at)
            VALUES ($name, $src, $tgt, $seg, $ctx, $deb, $theme, $tm, $glossary, $currency, $created);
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
        command.Parameters.AddWithValue("$currency", project.CurrencySymbol);
        command.Parameters.AddWithValue("$created", project.CreatedAt);
        return (long)(command.ExecuteScalar() ?? 0L);
    }

    private static void CopyChapters(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long newProjectId,
        long oldProjectId)
    {
        var chapters = new List<(long Id, string Title, string CreatedAt)>();
        using (var read = connection.CreateCommand())
        {
            read.Transaction = transaction;
            read.CommandText = "SELECT id, title, created_at FROM src.chapters WHERE project_id = $old ORDER BY id;";
            read.Parameters.AddWithValue("$old", oldProjectId);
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

            var segments = new List<(long Id, int Ordinal, string Source, string Target, string Status, string? UpdatedAt)>();
            using (var readSegments = connection.CreateCommand())
            {
                readSegments.Transaction = transaction;
                readSegments.CommandText = """
                    SELECT id, ordinal, source, target, status, updated_at
                    FROM src.segments WHERE chapter_id = $old ORDER BY ordinal;
                    """;
                readSegments.Parameters.AddWithValue("$old", oldId);
                using var segmentReader = readSegments.ExecuteReader();
                while (segmentReader.Read())
                {
                    segments.Add((
                        segmentReader.GetInt64(0),
                        segmentReader.GetInt32(1),
                        segmentReader.GetString(2),
                        segmentReader.GetString(3),
                        segmentReader.GetString(4),
                        segmentReader.IsDBNull(5) ? null : segmentReader.GetString(5)));
                }
            }

            foreach (var segment in segments)
            {
                long newSegmentId;
                using (var insertSegment = connection.CreateCommand())
                {
                    insertSegment.Transaction = transaction;
                    insertSegment.CommandText = """
                        INSERT INTO segments (chapter_id, ordinal, source, target, status, updated_at)
                        VALUES ($chapter, $ordinal, $source, $target, $status, $updated);
                        SELECT last_insert_rowid();
                        """;
                    insertSegment.Parameters.AddWithValue("$chapter", newChapterId);
                    insertSegment.Parameters.AddWithValue("$ordinal", segment.Ordinal);
                    insertSegment.Parameters.AddWithValue("$source", segment.Source);
                    insertSegment.Parameters.AddWithValue("$target", segment.Target);
                    insertSegment.Parameters.AddWithValue("$status", segment.Status);
                    insertSegment.Parameters.AddWithValue("$updated", (object?)segment.UpdatedAt ?? DBNull.Value);
                    newSegmentId = (long)(insertSegment.ExecuteScalar() ?? 0L);
                }

                using var notes = connection.CreateCommand();
                notes.Transaction = transaction;
                notes.CommandText = """
                    INSERT INTO segment_notes (segment_id, text, author, created_at, resolved)
                    SELECT $new, text, author, created_at, resolved
                    FROM src.segment_notes WHERE segment_id = $old;
                    """;
                notes.Parameters.AddWithValue("$new", newSegmentId);
                notes.Parameters.AddWithValue("$old", segment.Id);
                notes.ExecuteNonQuery();
            }
        }
    }

    private static void CopyEntries(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long newProjectId,
        long oldProjectId)
    {
        using (var glossary = connection.CreateCommand())
        {
            glossary.Transaction = transaction;
            glossary.CommandText = """
                INSERT INTO glossary_entries (project_id, source, target, note)
                SELECT $id, source, target, note FROM src.glossary_entries WHERE project_id = $old;
                """;
            glossary.Parameters.AddWithValue("$id", newProjectId);
            glossary.Parameters.AddWithValue("$old", oldProjectId);
            glossary.ExecuteNonQuery();
        }

        using var tm = connection.CreateCommand();
        tm.Transaction = transaction;
        tm.CommandText = """
            INSERT INTO tm_units (project_id, source, target, source_normalized)
            SELECT $id, source, target, source_normalized FROM src.tm_units WHERE project_id = $old;
            """;
        tm.Parameters.AddWithValue("$id", newProjectId);
        tm.Parameters.AddWithValue("$old", oldProjectId);
        tm.ExecuteNonQuery();
    }

    private static void CopyUsage(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long newProjectId,
        long oldProjectId)
    {
        using var usage = connection.CreateCommand();
        usage.Transaction = transaction;
        usage.CommandText = """
            INSERT INTO usage_records
                (project_id, session_id, provider, model, prompt_tokens, completion_tokens,
                 cached_tokens, cost, created_at)
            SELECT $id, session_id, provider, model, prompt_tokens, completion_tokens,
                   cached_tokens, cost, created_at
            FROM src.usage_records WHERE project_id = $old;
            """;
        usage.Parameters.AddWithValue("$id", newProjectId);
        usage.Parameters.AddWithValue("$old", oldProjectId);
        usage.ExecuteNonQuery();
    }

    private static void TryDelete(string path)
    {
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            try
            {
                if (File.Exists(path + suffix))
                {
                    File.Delete(path + suffix);
                }
            }
            catch
            {
                // The temp file is cleaned on the next attempt; the final file is intact.
            }
        }
    }

    private static void DetachSource(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "DETACH DATABASE src;";
        command.ExecuteNonQuery();
    }

    private static void CopyProject(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Project project,
        long glossaryOwner,
        long tmOwner)
    {
        Exec(connection, transaction, """
            INSERT INTO projects
                (id, name, source_lang, target_lang, segmentation_mode, fixed_context,
                 autosave_debounce_ms, theme, tm_threshold, glossary_threshold, currency_symbol, created_at)
            SELECT id, name, source_lang, target_lang, segmentation_mode, fixed_context,
                   autosave_debounce_ms, theme, tm_threshold, glossary_threshold, currency_symbol, created_at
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

        Exec(connection, transaction, """
            INSERT INTO segment_notes (segment_id, text, author, created_at, resolved)
            SELECT n.segment_id, n.text, n.author, n.created_at, n.resolved
            FROM src.segment_notes n
            JOIN src.segments s ON s.id = n.segment_id
            JOIN src.chapters c ON c.id = s.chapter_id
            WHERE c.project_id = $id;
            """, project.Id);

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
