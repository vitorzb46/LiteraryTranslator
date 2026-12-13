using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class RepositoryTests : IDisposable
{
    private readonly TestDatabase _test = new();

    public void Dispose() => _test.Dispose();

    [Fact]
    public void CreateProject_PersistsAcrossReopen()
    {
        var projects = new ProjectRepository(_test.Db);
        var project = new Project { Name = "Obra", SourceLanguage = "en", TargetLanguage = "pt-BR" };
        projects.Create(project);

        var reopened = new AppDatabase(_test.Path);
        var loaded = new ProjectRepository(reopened).Get(project.Id);

        Assert.NotNull(loaded);
        Assert.Equal("Obra", loaded!.Name);
        Assert.Equal(SegmentationMode.Paragraphs, loaded.Segmentation);
        Assert.Equal(1500, loaded.AutoSaveDebounceMs);
    }

    [Fact]
    public void CreateProject_PersistsTmThreshold()
    {
        var projects = new ProjectRepository(_test.Db);
        var project = new Project { Name = "A", TmThreshold = 0.85 };
        projects.Create(project);

        var loaded = projects.Get(project.Id);

        Assert.Equal(0.85, loaded!.TmThreshold, 3);
    }

    [Fact]
    public void GetAll_ReturnsProjectsOrdered()
    {
        var projects = new ProjectRepository(_test.Db);
        projects.Create(new Project { Name = "A" });
        projects.Create(new Project { Name = "B" });

        var all = projects.GetAll();

        Assert.Equal(2, all.Count);
        Assert.Equal("A", all[0].Name);
        Assert.Equal("B", all[1].Name);
    }

    [Fact]
    public void UpdatePreferences_PersistsDebounceAndTheme()
    {
        var projects = new ProjectRepository(_test.Db);
        var project = new Project { Name = "A" };
        projects.Create(project);

        projects.UpdatePreferences(project.Id, 900, "Dark");

        var reloaded = projects.Get(project.Id);
        Assert.NotNull(reloaded);
        Assert.Equal(900, reloaded!.AutoSaveDebounceMs);
        Assert.Equal("Dark", reloaded.Theme);
    }

    [Fact]
    public void Segments_AreStoredOrderedAndUpdateTarget()
    {
        var projects = new ProjectRepository(_test.Db);
        var project = new Project { Name = "A" };
        projects.Create(project);

        var chapters = new ChapterRepository(_test.Db);
        var chapter = new Chapter { ProjectId = project.Id, Title = "Capítulo 1" };
        chapters.Create(chapter);

        var segments = new SegmentRepository(_test.Db);
        segments.CreateMany(chapter.Id, new List<Segment>
        {
            new() { ChapterId = chapter.Id, Ordinal = 0, Source = "Hello" },
            new() { ChapterId = chapter.Id, Ordinal = 1, Source = "World" }
        });

        var stored = segments.GetByChapter(chapter.Id);
        Assert.Equal(2, stored.Count);
        Assert.Equal("Hello", stored[0].Source);
        Assert.Equal(SegmentStatus.Empty, stored[0].Status);

        segments.UpdateTarget(stored[0].Id, "Olá", SegmentStatus.Draft);

        var updated = segments.Get(stored[0].Id);
        Assert.Equal("Olá", updated!.Target);
        Assert.Equal(SegmentStatus.Draft, updated.Status);
    }

    [Fact]
    public void Progress_CountsTranslatedAndApproved()
    {
        var segments = new List<Segment>
        {
            new() { Status = SegmentStatus.Empty },
            new() { Status = SegmentStatus.Draft },
            new() { Status = SegmentStatus.Translated },
            new() { Status = SegmentStatus.NeedsReview },
            new() { Status = SegmentStatus.Approved }
        };

        Assert.Equal(40, ProgressCalculator.PercentTranslated(segments));
        Assert.Equal(0, ProgressCalculator.PercentTranslated(Array.Empty<Segment>()));
    }

    [Fact]
    public void Progress_FloorsInsteadOfRounding()
    {
        var oneOfThree = new List<Segment>
        {
            new() { Status = SegmentStatus.Translated },
            new() { Status = SegmentStatus.Empty },
            new() { Status = SegmentStatus.Empty }
        };

        var twoOfThree = new List<Segment>
        {
            new() { Status = SegmentStatus.Translated },
            new() { Status = SegmentStatus.Translated },
            new() { Status = SegmentStatus.Empty }
        };

        Assert.Equal(33, ProgressCalculator.PercentTranslated(oneOfThree));
        Assert.Equal(66, ProgressCalculator.PercentTranslated(twoOfThree));
    }

    [Fact]
    public void ReuseResources_LinksDictionaryAndTranslationMemory()
    {
        var projects = new ProjectRepository(_test.Db);
        var resources = new ProjectResourceRepository(_test.Db);
        var glossary = new GlossaryRepository(_test.Db);
        var tm = new TmRepository(_test.Db);
        var service = new ProjectService(projects, resources);

        var source = service.Create(new Project { Name = "Origem" }, null, null);
        glossary.Create(new GlossaryEntry { ProjectId = source.Id, Source = "moor", Target = "charneco" });
        tm.Create(new TmUnit { ProjectId = source.Id, Source = "Hello world", Target = "Olá mundo" });

        var reused = service.Create(new Project { Name = "Novo" }, source.Id, source.Id);

        Assert.Equal(1, glossary.CountByProject(reused.Id));
        Assert.Equal(1, tm.CountByProject(reused.Id));
        Assert.Equal(1, glossary.CountByProject(source.Id));

        // A write through the linked project lands on the shared owner resource.
        glossary.Create(new GlossaryEntry { ProjectId = reused.Id, Source = "lord", Target = "senhor" });
        Assert.Equal(2, glossary.CountByProject(source.Id));
    }

    [Fact]
    public void CreateProject_PersistsGlossaryThreshold()
    {
        var projects = new ProjectRepository(_test.Db);
        var project = new Project { Name = "A", GlossaryThreshold = 0.80 };
        projects.Create(project);

        var loaded = projects.Get(project.Id);

        Assert.Equal(0.80, loaded!.GlossaryThreshold, 3);
    }

    [Fact]
    public void SearchText_FindsSourceOrTargetAndOrdersByScore()
    {
        var projects = new ProjectRepository(_test.Db);
        var tm = new TmRepository(_test.Db);
        var project = new Project { Name = "A" };
        projects.Create(project);
        tm.Create(new TmUnit { ProjectId = project.Id, Source = "the moor", Target = "o charneco" });
        tm.Create(new TmUnit { ProjectId = project.Id, Source = "other", Target = "moor" });
        tm.Create(new TmUnit { ProjectId = project.Id, Source = "sea", Target = "o mar" });

        var hits = tm.SearchText(project.Id, "moor");

        Assert.Equal(2, hits.Count);
        Assert.All(hits, hit => Assert.True(
            hit.Unit.Source.Contains("moor", StringComparison.OrdinalIgnoreCase) ||
            hit.Unit.Target.Contains("moor", StringComparison.OrdinalIgnoreCase)));
        Assert.True(hits[0].Score >= hits[1].Score);
        Assert.All(hits, hit => Assert.Contains(
            "moor",
            hit.SourceContext + hit.TargetContext,
            StringComparison.OrdinalIgnoreCase));
        Assert.All(hits, hit => Assert.True(hit.SourceContext.Length <= 100 + "moor".Length + 2));
        Assert.Equal(1.0, hits[0].Score, 4);
        Assert.Equal("moor", hits[0].TargetContext);
        Assert.Equal("the moor", hits[1].SourceContext);
        Assert.Equal("o charneco", hits[1].TargetContext);
    }

    [Fact]
    public void LastPosition_Roundtrips()
    {
        var projects = new ProjectRepository(_test.Db);
        var project = new Project { Name = "A" };
        projects.Create(project);

        projects.UpdateLastPosition(project.Id, 10, 20);

        var stored = projects.Get(project.Id)!;
        Assert.Equal(10, stored.LastChapterId);
        Assert.Equal(20, stored.LastSegmentId);
    }

    [Fact]
    public void Backfill_AddsFinishedSegmentsAndIsIdempotent()
    {
        var projects = new ProjectRepository(_test.Db);
        var chapters = new ChapterRepository(_test.Db);
        var segments = new SegmentRepository(_test.Db);
        var tm = new TmRepository(_test.Db);
        var project = new Project { Name = "A" };
        projects.Create(project);
        var chapter = new Chapter { ProjectId = project.Id, Title = "C" };
        chapters.Create(chapter);
        segments.CreateMany(chapter.Id, new[]
        {
            new Segment { ChapterId = chapter.Id, Ordinal = 0, Source = "One.", Target = "Um.", Status = SegmentStatus.Translated },
            new Segment { ChapterId = chapter.Id, Ordinal = 1, Source = "Two.", Target = "Dois.", Status = SegmentStatus.Approved },
            new Segment { ChapterId = chapter.Id, Ordinal = 2, Source = "Three.", Target = "Três.", Status = SegmentStatus.Draft }
        });

        Assert.Equal(2, tm.BackfillFromProject(project.Id));
        Assert.Equal(2, tm.CountByProject(project.Id));
        Assert.Equal(0, tm.BackfillFromProject(project.Id));
        Assert.Equal(2, tm.CountByProject(project.Id));
    }

    [Fact]
    public void ProjectCurrency_RoundtripsAndUpdates()
    {
        var projects = new ProjectRepository(_test.Db);
        var project = new Project { Name = "A", CurrencySymbol = "R$" };
        projects.Create(project);

        Assert.Equal("R$", projects.Get(project.Id)!.CurrencySymbol);

        new ProjectSettingsService(projects).SetCurrencySymbol(project.Id, "€");

        Assert.Equal("€", projects.Get(project.Id)!.CurrencySymbol);
    }

    [Fact]
    public void SearchText_ContextIsCappedAtOneHundredCharacters()
    {
        var projects = new ProjectRepository(_test.Db);
        var tm = new TmRepository(_test.Db);
        var project = new Project { Name = "A" };
        projects.Create(project);
        tm.Create(new TmUnit
        {
            ProjectId = project.Id,
            Source = new string('a', 300) + "NEEDLE" + new string('b', 300),
            Target = "x"
        });

        var hit = Assert.Single(tm.SearchText(project.Id, "needle"));

        Assert.Equal("…" + new string('a', 50) + "NEEDLE" + new string('b', 50) + "…", hit.SourceContext);
    }

    [Fact]
    public void SearchText_EscapesLikeWildcards()
    {
        var projects = new ProjectRepository(_test.Db);
        var tm = new TmRepository(_test.Db);
        var project = new Project { Name = "A" };
        projects.Create(project);
        tm.Create(new TmUnit { ProjectId = project.Id, Source = "100% sure", Target = "x" });
        tm.Create(new TmUnit { ProjectId = project.Id, Source = "1000 sure", Target = "y" });

        var hit = Assert.Single(tm.SearchText(project.Id, "%"));

        Assert.Equal("100% sure", hit.Unit.Source);
    }

    [Fact]
    public void SearchText_LimitsToFiftyResults()
    {
        var projects = new ProjectRepository(_test.Db);
        var tm = new TmRepository(_test.Db);
        var project = new Project { Name = "A" };
        projects.Create(project);
        for (var i = 0; i < 60; i++)
        {
            tm.Create(new TmUnit { ProjectId = project.Id, Source = $"moor {i}", Target = "x" });
        }

        var hits = tm.SearchText(project.Id, "moor");

        Assert.Equal(50, hits.Count);
    }

    [Fact]
    public void Glossary_UpdateAndDelete()
    {
        var projects = new ProjectRepository(_test.Db);
        var glossary = new GlossaryRepository(_test.Db);
        var project = new Project { Name = "A" };
        projects.Create(project);

        var entry = new GlossaryEntry { ProjectId = project.Id, Source = "moor", Target = "charneco" };
        glossary.Create(entry);

        entry.Target = "mouro";
        glossary.Update(entry);
        Assert.Equal("mouro", glossary.GetByProject(project.Id).Single().Target);

        glossary.Delete(entry.Id);
        Assert.Empty(glossary.GetByProject(project.Id));
    }

    [Fact]
    public void ChainedReuse_ResolvesToTheRootResource()
    {
        var projects = new ProjectRepository(_test.Db);
        var resources = new ProjectResourceRepository(_test.Db);
        var glossary = new GlossaryRepository(_test.Db);
        var tm = new TmRepository(_test.Db);
        var service = new ProjectService(projects, resources);

        var a = service.Create(new Project { Name = "A" }, null, null);
        glossary.Create(new GlossaryEntry { ProjectId = a.Id, Source = "moor", Target = "charneco" });
        tm.Create(new TmUnit { ProjectId = a.Id, Source = "Hello world", Target = "Olá mundo" });

        var b = service.Create(new Project { Name = "B" }, a.Id, a.Id);
        var c = service.Create(new Project { Name = "C" }, b.Id, b.Id);

        Assert.Equal(1, glossary.CountByProject(c.Id));
        Assert.Equal(1, tm.CountByProject(c.Id));

        glossary.Create(new GlossaryEntry { ProjectId = c.Id, Source = "lord", Target = "senhor" });
        Assert.Equal(2, glossary.CountByProject(a.Id));
    }

    [Fact]
    public void CreateProject_CreatesExplicitEmptyResources()
    {
        var projects = new ProjectRepository(_test.Db);
        var resources = new ProjectResourceRepository(_test.Db);
        var service = new ProjectService(projects, resources);

        var project = service.Create(new Project { Name = "A" }, null, null);

        Assert.Equal(project.Id, resources.GetOwner(project.Id, ProjectResourceRepository.Glossary));
        Assert.Equal(project.Id, resources.GetOwner(project.Id, ProjectResourceRepository.TranslationMemory));
        Assert.Equal(0, new GlossaryRepository(_test.Db).CountByProject(project.Id));
        Assert.Equal(0, new TmRepository(_test.Db).CountByProject(project.Id));
    }

    [Fact]
    public void ChapterImport_CreatesSegmentPerParagraph()
    {
        var projects = new ProjectRepository(_test.Db);
        var project = new Project { Name = "A" };
        projects.Create(project);

        var import = new ChapterImportService(new ChapterRepository(_test.Db), new SegmentRepository(_test.Db));
        var chapter = import.Import(project.Id, "Cap 1", "Parágrafo A\n\nParágrafo B", SegmentationMode.Paragraphs);

        var segments = new SegmentRepository(_test.Db).GetByChapter(chapter.Id);

        Assert.Equal(2, segments.Count);
        Assert.Equal(SegmentStatus.Empty, segments[0].Status);
        Assert.Equal(0, segments[0].Paragraph);
        Assert.Equal(1, segments[1].Paragraph);
    }
}
