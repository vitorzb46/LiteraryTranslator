using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Microsoft.Data.Sqlite;

namespace LiteraryTranslator.Core.Data;

public sealed record TmCandidate(string Source, string Target, double Score);

public sealed record TmTextHit(TmUnit Unit, double Score, string SourceContext, string TargetContext);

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
    /// Saves a finished pair: updates the target of the unit with the same
    /// (owner, normalized source), otherwise inserts it. Empty or source==target pairs are ignored.
    /// </summary>
    public bool Upsert(long projectId, string source, string target)
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(target))
        {
            return false;
        }

        var normalized = TextSimilarity.Normalize(source);
        if (normalized.Length == 0 || normalized == TextSimilarity.Normalize(target))
        {
            return false;
        }

        var owner = ResolveOwner(projectId);
        using var connection = _db.Open();
        using var transaction = connection.BeginTransaction();

        using (var update = connection.CreateCommand())
        {
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE tm_units SET target = $target
                WHERE project_id = $project AND source_normalized = $normalized;
                """;
            update.Parameters.AddWithValue("$target", target);
            update.Parameters.AddWithValue("$project", owner);
            update.Parameters.AddWithValue("$normalized", normalized);
            if (update.ExecuteNonQuery() > 0)
            {
                transaction.Commit();
                return true;
            }
        }

        using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO tm_units (project_id, source, target, source_normalized)
                VALUES ($project, $source, $target, $normalized);
                """;
            insert.Parameters.AddWithValue("$project", owner);
            insert.Parameters.AddWithValue("$source", source);
            insert.Parameters.AddWithValue("$target", target);
            insert.Parameters.AddWithValue("$normalized", normalized);
            insert.ExecuteNonQuery();
        }

        transaction.Commit();
        return true;
    }

    /// <summary>
    /// One-time catch-up for projects translated before the editor fed the TM: inserts the pairs of
    /// translated/approved segments that are still missing. Idempotent; returns how many were added.
    /// </summary>
    public int BackfillFromProject(long projectId)
    {
        var owner = ResolveOwner(projectId);
        using var connection = _db.Open();
        using var transaction = connection.BeginTransaction();

        var known = new HashSet<string>(StringComparer.Ordinal);
        using (var read = connection.CreateCommand())
        {
            read.Transaction = transaction;
            read.CommandText = "SELECT source_normalized FROM tm_units WHERE project_id = $project;";
            read.Parameters.AddWithValue("$project", owner);
            using var reader = read.ExecuteReader();
            while (reader.Read())
            {
                known.Add(reader.GetString(0));
            }
        }

        var pairs = new List<(string Source, string Target)>();
        using (var read = connection.CreateCommand())
        {
            read.Transaction = transaction;
            read.CommandText = """
                SELECT s.source, s.target
                FROM segments s
                JOIN chapters c ON c.id = s.chapter_id
                WHERE c.project_id = $project
                  AND s.status IN ('translated', 'approved')
                  AND trim(s.source) <> '' AND trim(s.target) <> '';
                """;
            read.Parameters.AddWithValue("$project", projectId);
            using var reader = read.ExecuteReader();
            while (reader.Read())
            {
                pairs.Add((reader.GetString(0), reader.GetString(1)));
            }
        }

        var added = 0;
        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO tm_units (project_id, source, target, source_normalized)
            VALUES ($project, $source, $target, $normalized);
            """;
        var project = insert.Parameters.Add("$project", SqliteType.Integer);
        var source = insert.Parameters.Add("$source", SqliteType.Text);
        var target = insert.Parameters.Add("$target", SqliteType.Text);
        var normalized = insert.Parameters.Add("$normalized", SqliteType.Text);

        foreach (var (pairSource, pairTarget) in pairs)
        {
            var key = TextSimilarity.Normalize(pairSource);
            if (key.Length == 0 || key == TextSimilarity.Normalize(pairTarget) || !known.Add(key))
            {
                continue;
            }

            project.Value = owner;
            source.Value = pairSource;
            target.Value = pairTarget;
            normalized.Value = key;
            insert.ExecuteNonQuery();
            added++;
        }

        transaction.Commit();
        return added;
    }

    /// <summary>Imports many units in one connection and one transaction.</summary>
    public void CreateMany(IReadOnlyList<TmUnit> units)
    {
        if (units.Count == 0)
        {
            return;
        }

        var owner = ResolveOwner(units[0].ProjectId);
        using var connection = _db.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO tm_units (project_id, source, target, source_normalized)
            VALUES ($project, $source, $target, $normalized);
            """;
        var project = command.Parameters.Add("$project", SqliteType.Integer);
        var source = command.Parameters.Add("$source", SqliteType.Text);
        var target = command.Parameters.Add("$target", SqliteType.Text);
        var normalized = command.Parameters.Add("$normalized", SqliteType.Text);

        foreach (var unit in units)
        {
            project.Value = owner;
            source.Value = unit.Source;
            target.Value = unit.Target;
            normalized.Value = TextSimilarity.Normalize(unit.Source);
            command.ExecuteNonQuery();
            unit.ProjectId = owner;
        }

        transaction.Commit();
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
    /// S7-8: returns the units whose source or target contains <paramref name="term"/>, with up to
    /// 100 characters of context around the match, ordered by descending similarity (max 50).
    /// </summary>
    public IReadOnlyList<TmTextHit> SearchText(long projectId, string term, int max = 50)
    {
        var needle = (term ?? string.Empty).Trim();
        if (needle.Length == 0)
        {
            return [];
        }

        var normalized = TextSimilarity.Normalize(needle);
        var owner = ResolveOwner(projectId);
        var hits = new List<TmTextHit>();

        // Filter in SQL: a project may hold a large TM and the panel only needs the matches.
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, project_id, source, target
            FROM tm_units
            WHERE project_id = $project
              AND (source LIKE $like ESCAPE '\' OR target LIKE $like ESCAPE '\')
            ORDER BY id
            LIMIT 500;
            """;
        command.Parameters.AddWithValue("$project", owner);
        command.Parameters.AddWithValue("$like", "%" + EscapeLike(needle) + "%");
        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            var unit = new TmUnit
            {
                Id = reader.GetInt64(0),
                ProjectId = reader.GetInt64(1),
                Source = reader.GetString(2),
                Target = reader.GetString(3)
            };
            var sourceIndex = unit.Source.IndexOf(needle, StringComparison.OrdinalIgnoreCase);
            var targetIndex = unit.Target.IndexOf(needle, StringComparison.OrdinalIgnoreCase);
            if (sourceIndex < 0 && targetIndex < 0)
            {
                continue;
            }

            var score = Math.Max(
                TextSimilarity.Score(normalized, unit.Source),
                TextSimilarity.Score(normalized, unit.Target));

            hits.Add(new TmTextHit(
                unit,
                Math.Round(score, 4),
                BuildContext(unit.Source, needle, sourceIndex),
                BuildContext(unit.Target, needle, targetIndex)));
        }

        return [.. hits
            .OrderByDescending(hit => hit.Score)
            .ThenBy(hit => hit.Unit.Id)
            .Take(max)];
    }

    private static string EscapeLike(string value)
        => value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private static string BuildContext(string text, string term, int index)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        if (index < 0)
        {
            return text.Length <= 100 ? text : text[..100] + "…";
        }

        const int before = 50;
        var start = Math.Max(0, index - before);
        var end = Math.Min(text.Length, index + term.Length + before);
        var snippet = text[start..end];
        if (start > 0)
        {
            snippet = "…" + snippet;
        }

        if (end < text.Length)
        {
            snippet += "…";
        }

        return snippet;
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
