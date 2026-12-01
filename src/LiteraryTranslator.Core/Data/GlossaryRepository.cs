using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Data;

public sealed class GlossaryRepository
{
    private readonly AppDatabase _db;

    public GlossaryRepository(AppDatabase db) => _db = db;

    public long Create(GlossaryEntry entry)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO glossary_entries (project_id, source, target, note)
            VALUES ($project, $source, $target, $note);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$project", entry.ProjectId);
        command.Parameters.AddWithValue("$source", entry.Source);
        command.Parameters.AddWithValue("$target", entry.Target);
        command.Parameters.AddWithValue("$note", entry.Note);
        entry.Id = (long)(command.ExecuteScalar() ?? 0L);
        return entry.Id;
    }

    public long CountByProject(long projectId)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM glossary_entries WHERE project_id = $project;";
        command.Parameters.AddWithValue("$project", projectId);
        return (long)(command.ExecuteScalar() ?? 0L);
    }

    public void CloneFromProject(long sourceProjectId, long targetProjectId)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO glossary_entries (project_id, source, target, note)
            SELECT $target, source, target, note FROM glossary_entries WHERE project_id = $source;
            """;
        command.Parameters.AddWithValue("$target", targetProjectId);
        command.Parameters.AddWithValue("$source", sourceProjectId);
        command.ExecuteNonQuery();
    }
}
