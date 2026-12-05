namespace LiteraryTranslator.Core.Data;

/// <summary>
/// Maps a project to the project that owns its dictionary/TM. A new project gets an empty
/// resource of its own (owner = itself) or links to another project's resource (owner = source).
/// </summary>
public sealed class ProjectResourceRepository
{
    public const string Glossary = "glossary";
    public const string TranslationMemory = "tm";

    private readonly AppDatabase _db;

    public ProjectResourceRepository(AppDatabase db) => _db = db;

    public void Ensure(long projectId, string kind, long ownerProjectId)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO project_resources (project_id, kind, owner_project_id)
            VALUES ($project, $kind, $owner)
            ON CONFLICT(project_id, kind) DO UPDATE SET owner_project_id = excluded.owner_project_id;
            """;
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$kind", kind);
        command.Parameters.AddWithValue("$owner", ownerProjectId);
        command.ExecuteNonQuery();
    }

    /// <summary>
    /// Returns the resource owner, following links (A←B←C resolves to A) and falling back to the
    /// project itself for legacy rows.
    /// </summary>
    public long GetOwner(long projectId, string kind)
    {
        var current = projectId;
        for (var depth = 0; depth < 32; depth++)
        {
            var owner = QueryOwner(current, kind);
            if (owner is null || owner.Value == current)
            {
                return current;
            }

            current = owner.Value;
        }

        return current;
    }

    private long? QueryOwner(long projectId, string kind)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT owner_project_id FROM project_resources WHERE project_id = $project AND kind = $kind;";
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$kind", kind);
        return command.ExecuteScalar() is long owner ? owner : null;
    }
}
