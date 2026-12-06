using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class UsageServiceTests : IDisposable
{
    private readonly TestDatabase _test = new();
    private readonly Project _project;
    private readonly LlmProvider _provider = new()
    {
        Name = "OpenAI",
        Endpoint = "https://api.openai.com/v1",
        Model = "gpt-4o",
        InputPricePerMillion = 5,
        OutputPricePerMillion = 15
    };

    private readonly UsageService _usage;

    public UsageServiceTests()
    {
        var projects = new ProjectRepository(_test.Db);
        _project = new Project { Name = "A" };
        projects.Create(_project);
        _usage = new UsageService(new UsageRepository(_test.Db));
    }

    public void Dispose() => _test.Dispose();

    [Fact]
    public void Record_ComputesCostAndCacheRate()
    {
        var record = _usage.Record(_project, _provider, promptTokens: 1000, completionTokens: 500, cachedTokens: 600);

        Assert.Equal(0.0125, record.Cost, 6);
        Assert.Equal(0.6, record.CacheHitRate, 6);
    }

    [Fact]
    public void Summaries_AccumulateByProjectAndSession()
    {
        _usage.Record(_project, _provider, 1000, 500, 600);
        _usage.Record(_project, _provider, 1000, 500, 600);

        var project = _usage.GetProjectSummary(_project.Id);
        Assert.Equal(2, project.Calls);
        Assert.Equal(2000, project.PromptTokens);
        Assert.Equal(1200, project.CachedTokens);
        Assert.Equal(0.6, project.CacheHitRate, 6);
        Assert.Equal(0.025, project.Cost, 6);

        var session = _usage.GetSessionSummary();
        Assert.Equal(2, session.Calls);
    }

    [Fact]
    public void SessionSummary_DoesNotMixSessions()
    {
        _usage.Record(_project, _provider, 100, 100, 0);

        var other = new UsageService(new UsageRepository(_test.Db));
        Assert.Equal(0, other.GetSessionSummary().Calls);
        Assert.Equal(1, other.GetProjectSummary(_project.Id).Calls);
    }
}
