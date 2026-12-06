using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

/// <summary>
/// S4-21..23/34..37: one usage record per LLM call with the provider usage numbers, the estimated
/// cost and the cache hit rate; aggregation is available per project and per app session.
/// </summary>
public sealed class UsageService
{
    private readonly UsageRepository _usage;

    public UsageService(UsageRepository usage)
    {
        _usage = usage;
        SessionId = Guid.NewGuid().ToString("N");
    }

    public string SessionId { get; }

    public static double EstimateCost(LlmProvider provider, int promptTokens, int completionTokens)
        => promptTokens * provider.InputPricePerMillion / 1_000_000
           + completionTokens * provider.OutputPricePerMillion / 1_000_000;

    public UsageRecord Record(
        Project project,
        LlmProvider provider,
        int promptTokens,
        int completionTokens,
        int cachedTokens,
        DateTimeOffset? at = null)
    {
        var record = new UsageRecord
        {
            ProjectId = project.Id,
            SessionId = SessionId,
            Provider = provider.Name,
            Model = provider.Model,
            PromptTokens = promptTokens,
            CompletionTokens = completionTokens,
            CachedTokens = cachedTokens,
            Cost = EstimateCost(provider, promptTokens, completionTokens),
            CreatedAt = at ?? DateTimeOffset.UtcNow
        };

        _usage.Create(record);
        return record;
    }

    public UsageSummary GetProjectSummary(long projectId) => _usage.GetProjectSummary(projectId);

    public UsageSummary GetSessionSummary() => _usage.GetSessionSummary(SessionId);
}
