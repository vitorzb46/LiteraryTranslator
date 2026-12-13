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
        var kept = Assert.Single(tm.Search(projectId, "The Wang family owned shops and land.", 0.30));
        Assert.Equal(0.75, kept.Score, 4);
    }

    [Fact]
    public void TmSearch_ExactMatchBypassesTheThreshold()
    {
        var projectId = CreateProject();
        var tm = new TmRepository(_test.Db);
        tm.Create(new TmUnit { ProjectId = projectId, Source = "Tie Zhu sat by the road.", Target = "Tie Zhu sentou-se à beira da estrada." });

        var exact = tm.Search(projectId, "Tie Zhu sat by the road.", 1.00);
        Assert.Single(exact);
        Assert.Equal(1.0, exact[0].Score);

        Assert.Empty(tm.Search(projectId, "Tie Zhu sat by the roads.", 1.00));
    }

    [Fact]
    public void TmSearch_OrdersByScoreDescending()
    {
        var projectId = CreateProject();
        var tm = new TmRepository(_test.Db);
        tm.Create(new TmUnit { ProjectId = projectId, Source = "The Wang family owned shops.", Target = "A família Wang possuía lojas." });
        tm.Create(new TmUnit { ProjectId = projectId, Source = "The Wang family owned houses.", Target = "A família Wang possuía casas." });

        var candidates = tm.Search(projectId, "The Wang family owned shops.", 0.30);

        Assert.True(candidates.Count >= 2);
        Assert.Equal(1.0, candidates[0].Score);
        for (var index = 1; index < candidates.Count; index++)
        {
            Assert.True(candidates[index - 1].Score >= candidates[index].Score);
        }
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

        Assert.Equal(
            new[] { ("village", "vila"), ("daze", "devaneio") },
            matches.Select(m => (m.Entry.Source, m.Entry.Target)));
    }

    [Fact]
    public void GlossaryMatcher_RequiresHigherScoreForShortTerms()
    {
        var entries = new List<GlossaryEntry> { new() { Source = "mar", Target = "sea" } };

        // ~0.8667 lies between the default 0.85 threshold and the 0.90 short-term threshold.
        Assert.Equal(0.8667, TextSimilarity.JaroWinkler("mar", "marxist"), 4);
        Assert.Empty(GlossaryMatcher.Find(entries, "marxist"));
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

        var issue = Assert.Single(issues, i => i.Category == QaCategory.Tags);
        Assert.Equal("Tags <b> não pareadas ou cruzadas", issue.Message);
        Assert.True(issue.IsBlocking);
    }

    [Fact]
    public void Qa_AcceptsDialoguePunctuation()
    {
        var segment = new Segment { Source = "Hello.", Target = "Ele disse: \"Não vou.\"" };

        var issues = SegmentQa.Check(segment, Array.Empty<GlossaryEntry>());

        Assert.DoesNotContain(issues, issue => issue.Category == QaCategory.Punctuation &&
                                               issue.Message == "Falta de espaço após pontuação");
    }

    [Fact]
    public void Qa_IgnoresInlineTagsForPunctuation()
    {
        var segment = new Segment
        {
            Source = "Hello.",
            Target = "<i>Estou muito curioso para saber como um mortal conseguiu esse tipo de material.</i>"
        };

        var issues = SegmentQa.Check(segment, Array.Empty<GlossaryEntry>());

        Assert.DoesNotContain(issues, issue => issue.Category == QaCategory.Punctuation);
    }

    [Fact]
    public void Qa_StillFlagsMissingFinalPunctuationInsideTags()
    {
        var segment = new Segment { Source = "Hello.", Target = "<i>Olá mundo</i>" };

        var issues = SegmentQa.Check(segment, Array.Empty<GlossaryEntry>());

        Assert.Contains(
            issues,
            issue => issue.Category == QaCategory.Punctuation &&
                     issue.Message == "Pontuação final ausente");
    }

    [Fact]
    public void Qa_AcceptsEllipsisAndInterrobang()
    {
        var ellipsis = new Segment { Source = "Hello.", Target = "Não sei..." };
        var interrobang = new Segment { Source = "Hello.", Target = "O quê?!" };

        foreach (var segment in new[] { ellipsis, interrobang })
        {
            var issues = SegmentQa.Check(segment, Array.Empty<GlossaryEntry>());
            Assert.DoesNotContain(issues, issue => issue.Category == QaCategory.Punctuation &&
                                                   issue.Message == "Falta de espaço após pontuação");
        }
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
    public void TmSearch_FindsRawExactBeyondCandidateLimit()
    {
        var projectId = CreateProject();
        var tm = new TmRepository(_test.Db);
        tm.Create(new TmUnit { ProjectId = projectId, Source = "exact ancient sentence.", Target = "frase exata antiga." });
        for (var i = 0; i < 200; i++)
        {
            tm.Create(new TmUnit { ProjectId = projectId, Source = $"filler unit number {i}.", Target = $"unidade {i}." });
        }

        var candidates = tm.Search(projectId, "exact ancient sentence.");

        var best = Assert.Single(candidates);
        Assert.Equal(1.0, best.Score);
    }

    [Fact]
    public void TmSearch_FindsNormalizedExactBeyondCandidateLimit()
    {
        var projectId = CreateProject();
        var tm = new TmRepository(_test.Db);
        tm.Create(new TmUnit { ProjectId = projectId, Source = "Tie Zhu Sat By The Road.", Target = "Tie Zhu sentou-se à beira da estrada." });
        for (var i = 0; i < 200; i++)
        {
            tm.Create(new TmUnit { ProjectId = projectId, Source = $"filler unit number {i}.", Target = $"unidade {i}." });
        }

        var candidates = tm.Search(projectId, "tie zhu sat by the road.");

        var best = Assert.Single(candidates);
        Assert.Equal(1.0, best.Score);
    }

    [Fact]
    public void TmSearch_FindsExactShortSource()
    {
        var projectId = CreateProject();
        var tm = new TmRepository(_test.Db);
        tm.Create(new TmUnit { ProjectId = projectId, Source = "ab", Target = "cd" });
        for (var i = 0; i < 200; i++)
        {
            tm.Create(new TmUnit { ProjectId = projectId, Source = $"filler {i}", Target = $"x{i}" });
        }

        var candidates = tm.Search(projectId, "ab");

        var best = Assert.Single(candidates);
        Assert.Equal(1.0, best.Score);
    }

    [Fact]
    public void Qa_FlagsSwappedDayMonthDate()
    {
        var segment = new Segment { Source = "01/02/2024", Target = "02/01/2024" };

        var issues = SegmentQa.Check(segment, Array.Empty<GlossaryEntry>());

        var issue = Assert.Single(issues, i => i.Category == QaCategory.Date);
        Assert.Equal("Data ausente ou incorreta no destino: 2024-02-01", issue.Message);
    }

    [Fact]
    public void Qa_AcceptsEquivalentDateFormats()
    {
        var segment = new Segment { Source = "01/02/2024", Target = "2024-02-01" };

        var issues = SegmentQa.Check(segment, Array.Empty<GlossaryEntry>());

        Assert.DoesNotContain(issues, issue => issue.Category == QaCategory.Date);
    }

    [Fact]
    public void Qa_DoesNotFlagThousandsSeparatorOrTime()
    {
        var segment = new Segment
        {
            Source = "He had 1,000 reais at 10:30.",
            Target = "Ele tinha 1,000 reais às 10:30."
        };

        var issues = SegmentQa.Check(segment, Array.Empty<GlossaryEntry>());

        Assert.DoesNotContain(issues, issue => issue.Category == QaCategory.Punctuation);
    }

    [Fact]
    public void Qa_FlagsCrossedTags()
    {
        var segment = new Segment { Source = "Hello.", Target = "<b>x<i>y</b></i>" };

        var issues = SegmentQa.Check(segment, Array.Empty<GlossaryEntry>());

        var issue = Assert.Single(issues, i => i.Category == QaCategory.Tags);
        Assert.Equal("Tags <b> não pareadas ou cruzadas", issue.Message);
        Assert.True(issue.IsBlocking);
    }

    [Fact]
    public void Qa_FlagsSpaceBeforePunctuation()
    {
        var segment = new Segment { Source = "Hello, world.", Target = "Olá , mundo." };

        var issues = SegmentQa.Check(segment, Array.Empty<GlossaryEntry>());

        Assert.Contains(issues, issue => issue.Category == QaCategory.Punctuation && issue.Message.Contains("antes"));
    }

    [Fact]
    public void Qa_FlagsDraftAsBlocking()
    {
        var segment = new Segment { Source = "Hello.", Target = "Olá", Status = SegmentStatus.Draft };

        var issues = SegmentQa.Check(segment, Array.Empty<GlossaryEntry>());

        Assert.Contains(issues, issue => issue.Category == QaCategory.EmptyTarget && issue.IsBlocking);
    }

    [Fact]
    public void Qa_TerminologyIsWholeWord()
    {
        var glossary = new List<GlossaryEntry> { new() { Source = "mar", Target = "mar" } };
        var segment = new Segment { Source = "O mar é calmo.", Target = "Maravilha." };

        var issues = SegmentQa.Check(segment, glossary);

        Assert.Contains(issues, issue => issue.Category == QaCategory.Terminology);
    }

    [Fact]
    public void Qa_TerminologyAcceptsWholeWordTarget()
    {
        var glossary = new List<GlossaryEntry> { new() { Source = "mar", Target = "mar" } };
        var segment = new Segment { Source = "O mar é calmo.", Target = "O mar é calmo." };

        var issues = SegmentQa.Check(segment, glossary);

        Assert.DoesNotContain(issues, issue => issue.Category == QaCategory.Terminology);
    }

    [Fact]
    public void GlossaryThreshold_IsConfigurable()
    {
        var score = TextSimilarity.JaroWinkler("casa", "caza");
        Assert.InRange(score, 0.80, 0.89);

        var entries = new List<GlossaryEntry> { new() { Source = "casa", Target = "house" } };

        var included = GlossaryMatcher.Find(entries, "caza", Math.Max(0.80, score - 0.001));
        var excluded = GlossaryMatcher.Find(entries, "caza", Math.Min(0.90, score + 0.001));

        Assert.Single(included);
        Assert.Empty(excluded);
    }

    [Fact]
    public void CheckChapter_GroupsIssuesByCategory()
    {
        var glossary = new List<GlossaryEntry> { new() { Source = "village", Target = "aldeia" } };
        var segments = new List<Segment>
        {
            new() { Source = "Hello.", Target = "" },
            new() { Source = "01/02/2024", Target = "02/01/2024" }
        };

        var groups = SegmentQa.CheckChapter(segments, glossary);

        Assert.Collection(
            groups,
            g =>
            {
                Assert.Equal(QaCategory.EmptyTarget, g.Category);
                var f = Assert.Single(g.Findings);
                Assert.Equal(1, f.SegmentNumber);
            },
            g =>
            {
                Assert.Equal(QaCategory.Date, g.Category);
                Assert.Equal(2, Assert.Single(g.Findings).SegmentNumber);
            });
    }

    [Fact]
    public void Similarity_KeepsPrefixRewardInJaroWinkler()
    {
        Assert.True(TextSimilarity.JaroWinkler("translation", "translation") > 0.99);
        Assert.True(TextSimilarity.JaroWinkler("translation", "transform") > 0.70);
        Assert.True(TextSimilarity.JaroWinkler("translation", "zzzzz") < 0.70);
    }
}
