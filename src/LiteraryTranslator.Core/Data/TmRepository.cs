using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Microsoft.Data.Sqlite;

namespace LiteraryTranslator.Core.Data;

public sealed record TmCandidate(string Source, string Target, double Score);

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

    /// <summary>
    /// Two-stage lookup (criteria 5-7): FTS5 trigram narrows the candidates, then the N-Gram /
    /// Levenshtein score decides. An exact match scores 1.0 and is always returned.
    /// </summary>
    public IReadOnlyList<TmCandidate> Search(long projectId, string source, double threshold = 0.70, int max = 5)
    {
        var normalized = TextSimilarity.Normalize(source);
        if (normalized.Length == 0)
        {
            return Array.Empty<TmCandidate>();
        }

        var candidates = FetchCandidates(projectId, normalized);
        var scored = new List<TmCandidate>(candidates.Count);
        foreach (var (candidateSource, candidateTarget) in candidates)
        {
            var candidateNormalized = TextSimilarity.Normalize(candidateSource);
            var score = candidateNormalized == normalized
                ? 1.0
                : TextSimilarity.Score(normalized, candidateSource);

            if (score >= threshold)
            {
                scored.Add(new TmCandidate(candidateSource, candidateTarget, Math.Round(score, 4)));
            }
        }

        return scored
            .OrderByDescending(candidate => candidate.Score)
            .Take(max)
            .ToList();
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

    private List<(string Source, string Target)> FetchCandidates(long projectId, string normalized)
    {
        if (normalized.Length >= 3)
        {
            try
            {
                var candidates = FetchFromFts(projectId, normalized);
                if (candidates.Count > 0)
                {
                    return candidates;
                }
            }
            catch (SqliteException)
            {
                // FTS is an optimisation; fall through to the bounded scan below.
            }
        }

        return FetchRecent(projectId);
    }

    private List<(string Source, string Target)> FetchFromFts(long projectId, string normalized)
    {
        var trigrams = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i + 3 <= normalized.Length && trigrams.Count < 48; i++)
        {
            var gram = normalized.Substring(i, 3);
            if (gram.Trim().Length == 0)
            {
                continue;
            }

            trigrams.Add(gram);
        }

        if (trigrams.Count == 0)
        {
            return new List<(string, string)>();
        }

        var query = string.Join(" OR ", trigrams.Select(gram => "\"" + gram.Replace("\"", "\"\"") + "\""));

        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT u.source, u.target
            FROM tm_units_fts
            JOIN tm_units u ON u.id = tm_units_fts.rowid
            WHERE tm_units_fts MATCH $query AND u.project_id = $project
            LIMIT 120;
            """;
        command.Parameters.AddWithValue("$query", query);
        command.Parameters.AddWithValue("$project", projectId);
        using var reader = command.ExecuteReader();

        var results = new List<(string, string)>();
        while (reader.Read())
        {
            results.Add((reader.GetString(0), reader.GetString(1)));
        }

        return results;
    }

    private List<(string Source, string Target)> FetchRecent(long projectId)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT source, target FROM tm_units WHERE project_id = $project
            ORDER BY id DESC LIMIT 200;
            """;
        command.Parameters.AddWithValue("$project", projectId);
        using var reader = command.ExecuteReader();

        var results = new List<(string, string)>();
        while (reader.Read())
        {
            results.Add((reader.GetString(0), reader.GetString(1)));
        }

        return results;
    }
}
