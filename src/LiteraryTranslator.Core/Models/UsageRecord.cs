namespace LiteraryTranslator.Core.Models;

public sealed class UsageRecord
{
    public long Id { get; set; }
    public long ProjectId { get; set; }
    public string SessionId { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public int PromptTokens { get; set; }
    public int CompletionTokens { get; set; }
    public int CachedTokens { get; set; }
    public double Cost { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public double CacheHitRate => PromptTokens == 0 ? 0 : (double)CachedTokens / PromptTokens;
}

public sealed record UsageSummary(int Calls, long PromptTokens, long CompletionTokens, long CachedTokens, double Cost)
{
    public double CacheHitRate => PromptTokens == 0 ? 0 : (double)CachedTokens / PromptTokens;
}
