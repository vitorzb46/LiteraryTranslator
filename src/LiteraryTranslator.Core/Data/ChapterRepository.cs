using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Data;

public sealed class ChapterRepository
{
    private readonly AppDatabase _db;

    public ChapterRepository(AppDatabase db) => _db = db;

    public long Create(Chapter chapter)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO chapters (project_id, title, created_at)
            VALUES ($project, $title, $created);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$project", chapter.ProjectId);
        command.Parameters.AddWithValue("$title", chapter.Title);
        command.Parameters.AddWithValue("$created", chapter.CreatedAt.ToString("O"));

        chapter.Id = (long)(command.ExecuteScalar() ?? 0L);
        return chapter.Id;
    }

    public IReadOnlyList<Chapter> GetByProject(long projectId)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, project_id, title, created_at FROM chapters WHERE project_id = $project ORDER BY id;";
        command.Parameters.AddWithValue("$project", projectId);
        using var reader = command.ExecuteReader();

        var chapters = new List<Chapter>();
        while (reader.Read())
        {
            chapters.Add(new Chapter
            {
                Id = reader.GetInt64(0),
                ProjectId = reader.GetInt64(1),
                Title = reader.GetString(2),
                CreatedAt = DateTimeOffset.Parse(reader.GetString(3))
            });
        }

        return chapters;
    }

    /// <summary>Deletes the chapter; segments and their notes cascade.</summary>
    public void Delete(long id)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM chapters WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public Chapter? Get(long id)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, project_id, title, created_at FROM chapters WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;

        return new Chapter
        {
            Id = reader.GetInt64(0),
            ProjectId = reader.GetInt64(1),
            Title = reader.GetString(2),
            CreatedAt = DateTimeOffset.Parse(reader.GetString(3))
        };
    }
}
