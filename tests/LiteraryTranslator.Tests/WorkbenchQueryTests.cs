using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class WorkbenchQueryTests : IDisposable
{
    private readonly TestDatabase _test = new();

    public void Dispose() => _test.Dispose();

    private long CreateProject(string name = "Obra")
    {
        var projects = new ProjectRepository(_test.Db);
        var project = new Project { Name = name, SourceLanguage = "en", TargetLanguage = "pt-BR" };
        projects.Create(project);
        return project.Id;
    }

    [Fact]
    public void TmSearch_ReturnsExactMatchWithScoreOne()
    {
        var projectId = CreateProject();
        var tm = new TmRepository(_test.Db);
        tm.Create(new TmUnit { ProjectId = projectId, Source = "Tie Zhu sat by the road.", Target = "Tie Zhu sentou-se à beira da estrada." });

        var candidates = tm.Search(projectId, "Tie Zhu sat by the road.");

        var best = Assert.Single(candidates);
        Assert.Equal(1.0, best.Score);
        Assert.Equal("Tie Zhu sentou-se à beira da estrada.", best.Target);
    }

    [Fact]
    public void TmSearch_DropsCandidatesBelowThreshold()
    {
        var projectId = CreateProject();
        var tm = new TmRepository(_test.Db);
        tm.Create(new TmUnit { ProjectId = projectId, Source = "The Wang family owned shops.", Target = "A família Wang possuía lojas." });

        Assert.Empty(tm.Search(projectId, "Completely unrelated sentence about weather.", 0.70));
        Assert.NotEmpty(tm.Search(projectId, "The Wang family owned shops and land.", 0.30));
    }

    [Fact]
    public void TmSearch_IgnoresOtherProjects()
    {
        var mine = CreateProject("A");
        var other = CreateProject("B");
        var tm = new TmRepository(_test.Db);
        tm.Create(new TmUnit { ProjectId = other, Source = "Tie Zhu sat by the road.", Target = "Outro projeto." });

        Assert.Empty(tm.Search(mine, "Tie Zhu sat by the road."));
    }

    [Fact]
    public void GlossaryMatcher_FindsTermVerbatimAndSuggestsNearMiss()
    {
        var entries = new List<GlossaryEntry>
        {
            new() { Source = "village", Target = "vila" },
            new() { Source = "daze", Target = "devaneio" }
        };

        var matches = GlossaryMatcher.Find(entries, "Tie Zhu looked at the blue sky in a daze, near the village.");

        Assert.Equal(2, matches.Count);
        Assert.All(matches, match => Assert.Equal(1.0, match.Score));
    }

    [Fact]
    public void GlossaryMatcher_RequiresHigherScoreForShortTerms()
    {
        var entries = new List<GlossaryEntry> { new() { Source = "cão", Target = "dog" } };

        Assert.Empty(GlossaryMatcher.Find(entries, "cai"));
    }

    [Fact]
    public void GlossaryMatcher_DoesNotMatchInsideAnotherWord()
    {
        var entries = new List<GlossaryEntry> { new() { Source = "mar", Target = "sea" } };

        Assert.Empty(GlossaryMatcher.Find(entries, "Maravilha"));
    }

    [Fact]
    public void Qa_FlagsUnpairedTag()
    {
        var segment = new Segment { Source = "Hello.", Target = "<b>Olá" };

        var issues = SegmentQa.Check(segment, Array.Empty<GlossaryEntry>());

        Assert.Contains(issues, issue => issue.Category == QaCategory.Tags);
    }

    [Fact]
    public void Qa_FlagsDoubleSpace()
    {
        var segment = new Segment { Source = "Hello.", Target = "Olá  mundo." };

        var issues = SegmentQa.Check(segment, Array.Empty<GlossaryEntry>());

        Assert.Contains(issues, issue => issue.Category == QaCategory.Punctuation && issue.Message.Contains("duplicado"));
    }

    [Fact]
    public void Qa_FlagsEmptyTargetAsBlocking()
    {
        var segment = new Segment { Source = "Hello.", Target = "  " };

        var issue = Assert.Single(SegmentQa.Check(segment, Array.Empty<GlossaryEntry>()));
        Assert.Equal(QaCategory.EmptyTarget, issue.Category);
        Assert.True(issue.IsBlocking);
    }

    [Fact]
    public void Qa_FlagsMissingNumberAndUnusedGlossaryTerm()
    {
        var glossary = new List<GlossaryEntry> { new() { Source = "village", Target = "aldeia" } };
        var segment = new Segment
        {
            Source = "He left the village in 1998.",
            Target = "Ele deixou a vila."
        };

        var issues = SegmentQa.Check(segment, glossary);

        Assert.Contains(issues, issue => issue.Category == QaCategory.Numbers && issue.Message.Contains("1998"));
        Assert.Contains(issues, issue => issue.Category == QaCategory.Terminology && issue.Message.Contains("village"));
    }

    [Fact]
    public void Qa_AcceptsCleanSegment()
    {
        var glossary = new List<GlossaryEntry> { new() { Source = "village", Target = "aldeia" } };
        var segment = new Segment
        {
            Source = "He left the village in 1998.",
            Target = "Ele deixou a aldeia em 1998."
        };

        Assert.Empty(SegmentQa.Check(segment, glossary));
    }

    [Fact]
    public void GlossaryRepository_GetByProject_ReturnsOnlyThatProject()
    {
        var projectA = CreateProject("A");
        var projectB = CreateProject("B");
        var glossary = new GlossaryRepository(_test.Db);
        glossary.Create(new GlossaryEntry { ProjectId = projectA, Source = "village", Target = "aldeia" });
        glossary.Create(new GlossaryEntry { ProjectId = projectB, Source = "road", Target = "estrada" });

        var entries = glossary.GetByProject(projectA);

        var only = Assert.Single(entries);
        Assert.Equal("village", only.Source);
    }

    [Fact]
    public void Similarity_KeepsPrefixRewardInJaroWinkler()
    {
        Assert.True(TextSimilarity.JaroWinkler("translation", "translation") > 0.99);
        Assert.True(TextSimilarity.JaroWinkler("translation", "transform") > 0.70);
        Assert.True(TextSimilarity.JaroWinkler("translation", "zzzzz") < 0.70);
    }
}
