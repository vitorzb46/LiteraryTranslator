using LiteraryTranslator.Core.Models;
using Microsoft.Data.Sqlite;

namespace LiteraryTranslator.Core.Data;

public sealed class ProjectRepository
{
    private const string SelectColumns =
        "id, name, source_lang, target_lang, segmentation_mode, fixed_context, autosave_debounce_ms, theme, tm_threshold, glossary_threshold, currency_symbol, last_chapter_id, last_segment_id, created_at";

    private readonly AppDatabase _db;

    public ProjectRepository(AppDatabase db) => _db = db;

    public long Create(Project project)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO projects (name, source_lang, target_lang, segmentation_mode, fixed_context, autosave_debounce_ms, theme, tm_threshold, glossary_threshold, currency_symbol, last_chapter_id, last_segment_id, created_at)
            VALUES ($name, $src, $tgt, $seg, $ctx, $deb, $theme, $threshold, $glossaryThreshold, $currency, 0, 0, $created);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$name", project.Name);
        command.Parameters.AddWithValue("$src", project.SourceLanguage);
        command.Parameters.AddWithValue("$tgt", project.TargetLanguage);
        command.Parameters.AddWithValue("$seg", project.Segmentation == SegmentationMode.Sentences ? "sentences" : "paragraphs");
        command.Parameters.AddWithValue("$ctx", project.FixedContext);
        command.Parameters.AddWithValue("$deb", project.AutoSaveDebounceMs);
        command.Parameters.AddWithValue("$theme", project.Theme);
        command.Parameters.AddWithValue("$threshold", project.TmThreshold);
        command.Parameters.AddWithValue("$glossaryThreshold", project.GlossaryThreshold);
        command.Parameters.AddWithValue("$currency", project.CurrencySymbol);
        command.Parameters.AddWithValue("$created", project.CreatedAt.ToString("O"));

        project.Id = (long)(command.ExecuteScalar() ?? 0L);
        return project.Id;
    }

    public IReadOnlyList<Project> GetAll()
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {SelectColumns} FROM projects ORDER BY id;";
        using var reader = command.ExecuteReader();

        var projects = new List<Project>();
        while (reader.Read())
        {
            projects.Add(Map(reader));
        }

        return projects;
    }

    public Project? Get(long id)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {SelectColumns} FROM projects WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);

        using var reader = command.ExecuteReader();
        return reader.Read() ? Map(reader) : null;
    }

    /// <summary>Deletes the project; chapters, segments, notes, glossary, TM, resources and usage cascade.</summary>
    /// <summary>Remembers where the translator stopped so reopening the project returns there.</summary>
    public void UpdateLastPosition(long id, long chapterId, long segmentId)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE projects SET last_chapter_id = $chapter, last_segment_id = $segment WHERE id = $id;";
        command.Parameters.AddWithValue("$chapter", chapterId);
        command.Parameters.AddWithValue("$segment", segmentId);
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void Delete(long id)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM projects WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void UpdatePreferences(long id, int debounceMilliseconds, string theme)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE projects SET autosave_debounce_ms = $deb, theme = $theme WHERE id = $id;";
        command.Parameters.AddWithValue("$deb", debounceMilliseconds);
        command.Parameters.AddWithValue("$theme", theme);
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void UpdateFixedContext(long id, string context)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE projects SET fixed_context = $context WHERE id = $id;";
        command.Parameters.AddWithValue("$context", context);
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void UpdateSegmentation(long id, SegmentationMode mode)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE projects SET segmentation_mode = $mode WHERE id = $id;";
        command.Parameters.AddWithValue("$mode", mode == SegmentationMode.Sentences ? "sentences" : "paragraphs");
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void UpdateGlossaryThreshold(long id, double threshold)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE projects SET glossary_threshold = $threshold WHERE id = $id;";
        command.Parameters.AddWithValue("$threshold", threshold);
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void UpdateCurrencySymbol(long id, string symbol)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE projects SET currency_symbol = $symbol WHERE id = $id;";
        command.Parameters.AddWithValue("$symbol", symbol);
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void UpdateThreshold(long id, double threshold)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE projects SET tm_threshold = $threshold WHERE id = $id;";
        command.Parameters.AddWithValue("$threshold", threshold);
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    private static Project Map(SqliteDataReader reader) => new()
    {
        Id = reader.GetInt64(0),
        Name = reader.GetString(1),
        SourceLanguage = reader.GetString(2),
        TargetLanguage = reader.GetString(3),
        Segmentation = reader.GetString(4) == "sentences" ? SegmentationMode.Sentences : SegmentationMode.Paragraphs,
        FixedContext = reader.GetString(5),
        AutoSaveDebounceMs = reader.GetInt32(6),
        Theme = reader.GetString(7),
        TmThreshold = reader.GetDouble(8),
        GlossaryThreshold = reader.GetDouble(9),
        CurrencySymbol = reader.GetString(10),
        LastChapterId = reader.GetInt64(11),
        LastSegmentId = reader.GetInt64(12),
        CreatedAt = DateTimeOffset.Parse(reader.GetString(13))
    };
}
