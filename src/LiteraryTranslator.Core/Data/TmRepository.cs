using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Microsoft.Data.Sqlite;

namespace LiteraryTranslator.Core.Data;

public sealed record TmCandidate(string Source, string Target, double Score);

public sealed class TmRepository(AppDatabase db)
{
    private readonly AppDatabase _db = db;

    /// <summary>
    /// Inserts a new translation unit and returns its generated id.
    /// </summary>
    public long Create(TmUnit unit)
    {
        var owner = ResolveOwner(unit.ProjectId);
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO tm_units (project_id, source, target, source_normalized)
            VALUES ($project, $source, $target, $normalized);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$project", owner);
        command.Parameters.AddWithValue("$source", unit.Source);
        command.Parameters.AddWithValue("$target", unit.Target);
        command.Parameters.AddWithValue("$normalized", TextSimilarity.Normalize(unit.Source));
        unit.Id = (long)(command.ExecuteScalar() ?? 0L);
        unit.ProjectId = owner;
        return unit.Id;
    }

    /// <summary>
    /// Returns the number of translation units stored for the given project.
    /// </summary>
    public long CountByProject(long projectId)
    {
        var owner = ResolveOwner(projectId);
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM tm_units WHERE project_id = $project;";
        command.Parameters.AddWithValue("$project", owner);
        return (long)(command.ExecuteScalar() ?? 0L);
    }

    /// <summary>Returns every translation unit of the project (for TMX export).</summary>
    public IReadOnlyList<TmUnit> GetByProject(long projectId)
    {
        var owner = ResolveOwner(projectId);
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, project_id, source, target FROM tm_units WHERE project_id = $project ORDER BY id;";
        command.Parameters.AddWithValue("$project", owner);
        using var reader = command.ExecuteReader();

        var units = new List<TmUnit>();
        while (reader.Read())
        {
            units.Add(new TmUnit
            {
                Id = reader.GetInt64(0),
                ProjectId = reader.GetInt64(1),
                Source = reader.GetString(2),
                Target = reader.GetString(3)
            });
        }

        return units;
    }

    /// <summary>
    /// Finds the best-matching translation units for <paramref name="source"/>.
    /// FTS5 trigram narrows the candidates, then N-Gram / Levenshtein scoring filters by
    /// <paramref name="threshold"/>; exact matches always score 1.0. Returns the top
    /// <paramref name="max"/> results ordered by descending score.
    /// </summary>
    public IReadOnlyList<TmCandidate> Search(long projectId, string source, double threshold = 0.70, int max = 5)
    {
        var normalized = TextSimilarity.Normalize(source);
        if (normalized.Length == 0) return [];

        var candidates = FetchCandidates(ResolveOwner(projectId), source, normalized);
        var scored = new List<TmCandidate>(candidates.Count);
        foreach (var (candidateSource, candidateTarget) in candidates)
        {
            var candidateNormalized = TextSimilarity.Normalize(candidateSource);
            var score = candidateNormalized == normalized
                ? 1.0
                : TextSimilarity.Score(normalized, candidateSource);

            if (score >= threshold)
                scored.Add(new TmCandidate(candidateSource, candidateTarget, Math.Round(score, 4)));
        }

        return [.. scored
            .OrderByDescending(candidate => candidate.Score)
            .Take(max)];
    }

    /// <summary>
    /// Copies all translation units from <paramref name="sourceProjectId"/> into <paramref name="targetProjectId"/>.
    /// </summary>
    public void CloneFromProject(long sourceProjectId, long targetProjectId)
    {
        var sourceOwner = ResolveOwner(sourceProjectId);
        var targetOwner = ResolveOwner(targetProjectId);
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO tm_units (project_id, source, target, source_normalized)
            SELECT $target, source, target, source_normalized FROM tm_units WHERE project_id = $source;
            """;
        command.Parameters.AddWithValue("$target", targetOwner);
        command.Parameters.AddWithValue("$source", sourceOwner);
        command.ExecuteNonQuery();
    }

    private long ResolveOwner(long projectId)
        => new ProjectResourceRepository(_db).GetOwner(projectId, ProjectResourceRepository.TranslationMemory);

    private List<(string Source, string Target)> FetchCandidates(long projectId, string source, string normalized)
    {
        // We use a Dictionary to avoid duplicates between the exact match and the FTS5
        var results = new Dictionary<string, (string Source, string Target)>(StringComparer.Ordinal);
        
        // B4 (S3): the normalized exact match is resolved before the FTS, so a large TM cannot
        // push it out of the LIMIT.
        FetchExactNormalized(projectId, normalized, results);

        // FTS5 trigram lookup
        if (normalized.Length >= 3)
        {
            try { FetchFromFts(projectId, normalized, results); }
            catch (SqliteException) {}
        }

        // Fallback
        if (results.Count == 0) FetchRecent(projectId, results);

        return [.. results.Values];
    }

    private void FetchExactNormalized(long projectId, string normalized, Dictionary<string, (string Source, string Target)> results)
    {
        if (normalized.Length == 0) return;

        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT source, target FROM tm_units WHERE project_id = $project AND source_normalized = $normalized LIMIT 1;";
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$normalized", normalized);
        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            var src = reader.GetString(0);
            results[src] = (src, reader.GetString(1));
        }
    }

    private void FetchFromFts(long projectId, string normalized, Dictionary<string, (string Source, string Target)> results)
    {
        var trigrams = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i + 3 <= normalized.Length && trigrams.Count < 48; i++)
        {
            var gram = normalized.Substring(i, 3);
            if (gram.Trim().Length == 0) continue;

            trigrams.Add(gram);
        }

        if (trigrams.Count == 0) return;

        // S3-5's stage 1 runs over TmUnit.source only; a target-only hit must not take a candidate slot.
        var query = string.Join(
            " OR ",
            trigrams.Select(gram => "source : \"" + gram.Replace("\"", "\"\"") + "\""));

        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        // ORDER BY bm25 garante que os matches mais próximos sobrevivam ao LIMIT 120
        command.CommandText = """
            SELECT u.source, u.target
            FROM tm_units_fts
            JOIN tm_units u ON u.id = tm_units_fts.rowid
            WHERE tm_units_fts MATCH $query AND u.project_id = $project
            ORDER BY bm25(tm_units_fts)
            LIMIT 120;
            """;
        command.Parameters.AddWithValue("$query", query);
        command.Parameters.AddWithValue("$project", projectId);
        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            var src = reader.GetString(0);
            results.TryAdd(src, (src, reader.GetString(1)));
        }
    }

    private void FetchRecent(long projectId, Dictionary<string, (string Source, string Target)> results)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT source, target FROM tm_units WHERE project_id = $project
            ORDER BY id DESC LIMIT 200;
            """;
        command.Parameters.AddWithValue("$project", projectId);
        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            var src = reader.GetString(0);
            results.TryAdd(src, (src, reader.GetString(1)));
        }
    }
}
