using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using Xunit;

namespace LiteraryTranslator.Tests;

public class SegmentNoteRepositoryTests : IDisposable
{
    private readonly TestDatabase _test = new();
    private readonly Segment _segment;

    public SegmentNoteRepositoryTests()
    {
        var project = new Project { Name = "A" };
        new ProjectRepository(_test.Db).Create(project);
        var chapter = new Chapter { ProjectId = project.Id, Title = "Cap" };
        new ChapterRepository(_test.Db).Create(chapter);
        _segment = new Segment { Source = "Hello." };
        new SegmentRepository(_test.Db).CreateMany(chapter.Id, new[] { _segment });
    }

    public void Dispose() => _test.Dispose();

    [Fact]
    public void Notes_AreListedNewestFirstAndCanBeResolvedAndDeleted()
    {
        var notes = new SegmentNoteRepository(_test.Db);
        var first = notes.Create(new SegmentNote
        {
            SegmentId = _segment.Id,
            Text = "primeira",
            Author = "A",
            CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-2)
        });
        var second = notes.Create(new SegmentNote
        {
            SegmentId = _segment.Id,
            Text = "segunda",
            Author = "B",
            CreatedAt = DateTimeOffset.UtcNow
        });

        var list = notes.GetBySegment(_segment.Id);

        Assert.Equal(2, list.Count);
        Assert.Equal("segunda", list[0].Text);
        Assert.Equal(2, notes.CountBySegment(_segment.Id));

        notes.SetResolved(second, true);
        Assert.True(notes.GetBySegment(_segment.Id).Single(note => note.Id == second).Resolved);

        notes.Delete(first);
        Assert.Single(notes.GetBySegment(_segment.Id));
    }

    [Fact]
    public void CountsByChapter_ReturnsTheCountPerSegment()
    {
        var notes = new SegmentNoteRepository(_test.Db);
        notes.Create(new SegmentNote
        {
            SegmentId = _segment.Id,
            Text = "a",
            Author = "A",
            CreatedAt = DateTimeOffset.UtcNow
        });
        notes.Create(new SegmentNote
        {
            SegmentId = _segment.Id,
            Text = "b",
            Author = "A",
            CreatedAt = DateTimeOffset.UtcNow
        });

        var resolved = notes.Create(new SegmentNote
        {
            SegmentId = _segment.Id,
            Text = "c",
            Author = "A",
            CreatedAt = DateTimeOffset.UtcNow
        });
        notes.SetResolved(resolved, true);

        var counts = notes.CountsByChapter(_segment.ChapterId);

        Assert.Equal(2, counts[_segment.Id]);
    }
}
