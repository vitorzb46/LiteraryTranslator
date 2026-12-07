using System.Text.Json;
using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using Microsoft.Data.Sqlite;

namespace LiteraryTranslator.Core.Services;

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
