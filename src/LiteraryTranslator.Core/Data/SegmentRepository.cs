using LiteraryTranslator.Core.Models;
using Microsoft.Data.Sqlite;

namespace LiteraryTranslator.Core.Data;

public sealed class SegmentRepository
{
    private readonly AppDatabase _db;

    public SegmentRepository(AppDatabase db) => _db = db;

    public void CreateMany(long chapterId, IReadOnlyList<Segment> segments)
    {
        using var connection = _db.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO segments (chapter_id, ordinal, paragraph, source, target, status, updated_at)
            VALUES ($chapter, $ordinal, $paragraph, $source, $target, $status, $updated);
            SELECT last_insert_rowid();
            """;

        var ordinalParam = command.Parameters.Add("$ordinal", Microsoft.Data.Sqlite.SqliteType.Integer);
        var paragraphParam = command.Parameters.Add("$paragraph", Microsoft.Data.Sqlite.SqliteType.Integer);
        var sourceParam = command.Parameters.Add("$source", Microsoft.Data.Sqlite.SqliteType.Text);
        var targetParam = command.Parameters.Add("$target", Microsoft.Data.Sqlite.SqliteType.Text);
        var statusParam = command.Parameters.Add("$status", Microsoft.Data.Sqlite.SqliteType.Text);
        var updatedParam = command.Parameters.Add("$updated", Microsoft.Data.Sqlite.SqliteType.Text);
        var chapterParam = command.Parameters.Add("$chapter", Microsoft.Data.Sqlite.SqliteType.Integer);
        chapterParam.Value = chapterId;

        for (var i = 0; i < segments.Count; i++)
        {
            var segment = segments[i];
            ordinalParam.Value = i;
            paragraphParam.Value = segment.Paragraph;
            sourceParam.Value = segment.Source;
            targetParam.Value = segment.Target;
            statusParam.Value = segment.Status.ToStorage();
            updatedParam.Value = segment.UpdatedAt?.ToString("O") ?? (object)DBNull.Value;

            segment.Ordinal = i;
            segment.ChapterId = chapterId;
            segment.Id = (long)(command.ExecuteScalar() ?? 0L);
        }

        transaction.Commit();
    }

    public IReadOnlyList<Segment> GetByChapter(long chapterId)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, chapter_id, ordinal, paragraph, source, target, status, updated_at
            FROM segments WHERE chapter_id = $chapter ORDER BY ordinal;
            """;
        command.Parameters.AddWithValue("$chapter", chapterId);
        using var reader = command.ExecuteReader();

        var segments = new List<Segment>();
        while (reader.Read())
        {
            segments.Add(Map(reader));
        }

        return segments;
    }

    public Segment? Get(long id)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, chapter_id, ordinal, paragraph, source, target, status, updated_at
            FROM segments WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        return reader.Read() ? Map(reader) : null;
    }

    public void UpdateTarget(long id, string target, SegmentStatus status)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE segments SET target = $target, status = $status, updated_at = $updated WHERE id = $id;";
        command.Parameters.AddWithValue("$target", target);
        command.Parameters.AddWithValue("$status", status.ToStorage());
        command.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void UpdateSource(long id, string source)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE segments SET source = $source, updated_at = $updated WHERE id = $id;";
        command.Parameters.AddWithValue("$source", source);
        command.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    /// <summary>Writes all matched segments in one connection and one transaction.</summary>
    public void UpdateMany(IReadOnlyList<Segment> segments, bool source)
    {
        if (segments.Count == 0)
        {
            return;
        }

        using var connection = _db.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = source
            ? "UPDATE segments SET source = $text, updated_at = $updated WHERE id = $id;"
            : "UPDATE segments SET target = $text, status = $status, updated_at = $updated WHERE id = $id;";
        var text = command.Parameters.Add("$text", SqliteType.Text);
        var status = command.Parameters.Add("$status", SqliteType.Text);
        var updated = command.Parameters.Add("$updated", SqliteType.Text);
        var id = command.Parameters.Add("$id", SqliteType.Integer);
        var now = DateTimeOffset.UtcNow.ToString("O");

        foreach (var segment in segments)
        {
            text.Value = source ? segment.Source : segment.Target;
            status.Value = segment.Status.ToStorage();
            updated.Value = now;
            id.Value = segment.Id;
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public void UpdateStatus(long id, SegmentStatus status)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE segments SET status = $status, updated_at = $updated WHERE id = $id;";
        command.Parameters.AddWithValue("$status", status.ToStorage());
        command.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    private static Segment Map(Microsoft.Data.Sqlite.SqliteDataReader reader) => new()
    {
        Id = reader.GetInt64(0),
        ChapterId = reader.GetInt64(1),
        Ordinal = reader.GetInt32(2),
        Paragraph = reader.GetInt32(3),
        Source = reader.GetString(4),
        Target = reader.GetString(5),
        Status = SegmentStatusExtensions.FromStorage(reader.GetString(6)),
        UpdatedAt = reader.IsDBNull(7) ? null : DateTimeOffset.Parse(reader.GetString(7))
    };
}
