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

    /// <summary>Imports many terms in one connection and one transaction.</summary>
    public void CreateMany(IReadOnlyList<GlossaryEntry> entries)
    {
        if (entries.Count == 0)
        {
            return;
        }

        var owner = ResolveOwner(entries[0].ProjectId);
        using var connection = _db.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO glossary_entries (project_id, source, target, note)
            VALUES ($project, $source, $target, $note);
            """;
        var project = command.Parameters.Add("$project", SqliteType.Integer);
        var source = command.Parameters.Add("$source", SqliteType.Text);
        var target = command.Parameters.Add("$target", SqliteType.Text);
        var note = command.Parameters.Add("$note", SqliteType.Text);

        foreach (var entry in entries)
        {
            project.Value = owner;
            source.Value = entry.Source;
            target.Value = entry.Target;
            note.Value = entry.Note;
            command.ExecuteNonQuery();
            entry.ProjectId = owner;
        }

        transaction.Commit();
    }

    public void Update(GlossaryEntry entry)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE glossary_entries SET source = $source, target = $target, note = $note WHERE id = $id;";
        command.Parameters.AddWithValue("$source", entry.Source);
        command.Parameters.AddWithValue("$target", entry.Target);
        command.Parameters.AddWithValue("$note", entry.Note);
        command.Parameters.AddWithValue("$id", entry.Id);
        command.ExecuteNonQuery();
    }

    public void Delete(long id)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM glossary_entries WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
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
        => new ProjectResourceRepository(_db).GetOwner(projectId, ProjectResourceRepository.Glossary);
}
