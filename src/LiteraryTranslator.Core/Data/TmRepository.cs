using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Data;

public sealed class TmRepository
{
    private readonly AppDatabase _db;

    public TmRepository(AppDatabase db) => _db = db;

    public long Create(TmUnit unit)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO tm_units (project_id, source, target)
            VALUES ($project, $source, $target);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$project", unit.ProjectId);
        command.Parameters.AddWithValue("$source", unit.Source);
        command.Parameters.AddWithValue("$target", unit.Target);
        unit.Id = (long)(command.ExecuteScalar() ?? 0L);
        return unit.Id;
    }

    public long CountByProject(long projectId)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM tm_units WHERE project_id = $project;";
        command.Parameters.AddWithValue("$project", projectId);
        return (long)(command.ExecuteScalar() ?? 0L);
    }

    public void CloneFromProject(long sourceProjectId, long targetProjectId)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO tm_units (project_id, source, target)
            SELECT $target, source, target FROM tm_units WHERE project_id = $source;
            """;
        command.Parameters.AddWithValue("$target", targetProjectId);
        command.Parameters.AddWithValue("$source", sourceProjectId);
        command.ExecuteNonQuery();
    }
}
