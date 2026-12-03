using LiteraryTranslator.Core.Models;
using Microsoft.Data.Sqlite;

namespace LiteraryTranslator.Core.Data;

public sealed class GlossaryRepository
{
    private readonly AppDatabase _db;

    public GlossaryRepository(AppDatabase db) => _db = db;

    public long Create(GlossaryEntry entry)
    {
        var owner = ResolveOwner(entry.ProjectId);
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO glossary_entries (project_id, source, target, note)
            VALUES ($project, $source, $target, $note);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$project", owner);
        command.Parameters.AddWithValue("$source", entry.Source);
        command.Parameters.AddWithValue("$target", entry.Target);
        command.Parameters.AddWithValue("$note", entry.Note);
        entry.Id = (long)(command.ExecuteScalar() ?? 0L);
        entry.ProjectId = owner;
        return entry.Id;
    }

    public long CountByProject(long projectId)
    {
        var owner = ResolveOwner(projectId);
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM glossary_entries WHERE project_id = $project;";
        command.Parameters.AddWithValue("$project", owner);
        return (long)(command.ExecuteScalar() ?? 0L);
    }

    public IReadOnlyList<GlossaryEntry> GetByProject(long projectId)
    {
        var owner = ResolveOwner(projectId);
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, project_id, source, target, note
            FROM glossary_entries WHERE project_id = $project
            ORDER BY source;
            """;
        command.Parameters.AddWithValue("$project", owner);
        using var reader = command.ExecuteReader();

        var entries = new List<GlossaryEntry>();
        while (reader.Read())
        {
            entries.Add(new GlossaryEntry
            {
                Id = reader.GetInt64(0),
                ProjectId = reader.GetInt64(1),
                Source = reader.GetString(2),
                Target = reader.GetString(3),
                Note = reader.GetString(4)
            });
        }

        return entries;
    }

    public void CloneFromProject(long sourceProjectId, long targetProjectId)
    {
        var sourceOwner = ResolveOwner(sourceProjectId);
        var targetOwner = ResolveOwner(targetProjectId);
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO glossary_entries (project_id, source, target, note)
            SELECT $target, source, target, note FROM glossary_entries WHERE project_id = $source;
            """;
        command.Parameters.AddWithValue("$target", targetOwner);
        command.Parameters.AddWithValue("$source", sourceOwner);
        command.ExecuteNonQuery();
    }

    private long ResolveOwner(long projectId)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT owner_project_id FROM project_resources WHERE project_id = $project AND kind = 'glossary';";
        command.Parameters.AddWithValue("$project", projectId);
        return command.ExecuteScalar() is long owner ? owner : projectId;
    }
}
