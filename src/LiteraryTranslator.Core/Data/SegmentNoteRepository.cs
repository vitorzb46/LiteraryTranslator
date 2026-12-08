using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Data;

/// <summary>S7-9..11: persistence of per-segment notes.</summary>
public sealed class SegmentNoteRepository
{
    private readonly AppDatabase _db;

    public SegmentNoteRepository(AppDatabase db) => _db = db;

    public long Create(SegmentNote note)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO segment_notes (segment_id, text, author, created_at, resolved)
            VALUES ($segment, $text, $author, $created, $resolved);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$segment", note.SegmentId);
        command.Parameters.AddWithValue("$text", note.Text);
        command.Parameters.AddWithValue("$author", note.Author);
        command.Parameters.AddWithValue("$created", note.CreatedAt.ToString("O"));
        command.Parameters.AddWithValue("$resolved", note.Resolved ? 1 : 0);

        note.Id = (long)(command.ExecuteScalar() ?? 0L);
        return note.Id;
    }

    public IReadOnlyList<SegmentNote> GetBySegment(long segmentId)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, segment_id, text, author, created_at, resolved
            FROM segment_notes
            WHERE segment_id = $segment
            ORDER BY created_at DESC, id DESC;
            """;
        command.Parameters.AddWithValue("$segment", segmentId);
        using var reader = command.ExecuteReader();

        var notes = new List<SegmentNote>();
        while (reader.Read())
        {
            notes.Add(new SegmentNote
            {
                Id = reader.GetInt64(0),
                SegmentId = reader.GetInt64(1),
                Text = reader.GetString(2),
                Author = reader.GetString(3),
                CreatedAt = DateTimeOffset.Parse(reader.GetString(4)),
                Resolved = reader.GetInt64(5) != 0
            });
        }

        return notes;
    }

    public void SetResolved(long noteId, bool resolved)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE segment_notes SET resolved = $resolved WHERE id = $id;";
        command.Parameters.AddWithValue("$resolved", resolved ? 1 : 0);
        command.Parameters.AddWithValue("$id", noteId);
        command.ExecuteNonQuery();
    }

    public void Delete(long noteId)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM segment_notes WHERE id = $id;";
        command.Parameters.AddWithValue("$id", noteId);
        command.ExecuteNonQuery();
    }

    public int CountBySegment(long segmentId)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM segment_notes WHERE segment_id = $segment;";
        command.Parameters.AddWithValue("$segment", segmentId);
        return (int)(long)(command.ExecuteScalar() ?? 0L);
    }

    public IReadOnlyDictionary<long, int> CountsByChapter(long chapterId)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT n.segment_id, COUNT(*)
            FROM segment_notes n
            JOIN segments s ON s.id = n.segment_id
            WHERE s.chapter_id = $chapter AND n.resolved = 0
            GROUP BY n.segment_id;
            """;
        command.Parameters.AddWithValue("$chapter", chapterId);
        using var reader = command.ExecuteReader();

        var counts = new Dictionary<long, int>();
        while (reader.Read())
        {
            counts[reader.GetInt64(0)] = (int)reader.GetInt64(1);
        }

        return counts;
    }
}
