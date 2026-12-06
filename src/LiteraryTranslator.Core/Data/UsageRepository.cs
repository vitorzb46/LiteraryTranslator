using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Data;

public sealed class UsageRepository
{
    private readonly AppDatabase _db;

    public UsageRepository(AppDatabase db) => _db = db;

    public long Create(UsageRecord record)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO usage_records
                (project_id, session_id, provider, model, prompt_tokens, completion_tokens, cached_tokens, cost, created_at)
            VALUES ($project, $session, $provider, $model, $prompt, $completion, $cached, $cost, $created);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$project", record.ProjectId);
        command.Parameters.AddWithValue("$session", record.SessionId);
        command.Parameters.AddWithValue("$provider", record.Provider);
        command.Parameters.AddWithValue("$model", record.Model);
        command.Parameters.AddWithValue("$prompt", record.PromptTokens);
        command.Parameters.AddWithValue("$completion", record.CompletionTokens);
        command.Parameters.AddWithValue("$cached", record.CachedTokens);
        command.Parameters.AddWithValue("$cost", record.Cost);
        command.Parameters.AddWithValue("$created", record.CreatedAt.ToString("O"));
        record.Id = (long)(command.ExecuteScalar() ?? 0L);
        return record.Id;
    }

    public UsageSummary GetProjectSummary(long projectId) => Sum("project_id = $id", projectId);

    public UsageSummary GetSessionSummary(string sessionId) => Sum("session_id = $id", sessionId);

    private UsageSummary Sum(string where, object value)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT COUNT(*),
                   COALESCE(SUM(prompt_tokens), 0),
                   COALESCE(SUM(completion_tokens), 0),
                   COALESCE(SUM(cached_tokens), 0),
                   COALESCE(SUM(cost), 0)
            FROM usage_records WHERE {where};
            """;
        command.Parameters.AddWithValue("$id", value);
        using var reader = command.ExecuteReader();
        reader.Read();
        return new UsageSummary(
            (int)reader.GetInt64(0),
            reader.GetInt64(1),
            reader.GetInt64(2),
            reader.GetInt64(3),
            reader.GetDouble(4));
    }
}
