using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

public sealed class ChapterImportService
{
    private readonly ChapterRepository _chapters;
    private readonly SegmentRepository _segments;

    public ChapterImportService(ChapterRepository chapters, SegmentRepository segments)
    {
        _chapters = chapters;
        _segments = segments;
    }

    public Chapter Import(long projectId, string title, string text, SegmentationMode mode)
    {
        var parts = Segmenter.SplitWithParagraphs(text, mode);
        var chapter = new Chapter
        {
            ProjectId = projectId,
            Title = title
        };

        _chapters.Create(chapter);

        var segments = parts
            .Select((part, ordinal) => new Segment
            {
                ChapterId = chapter.Id,
                Ordinal = ordinal,
                Paragraph = part.Paragraph,
                Source = part.Text,
                Target = string.Empty,
                Status = SegmentStatus.Empty
            })
            .ToList();

        _segments.CreateMany(chapter.Id, segments);
        return chapter;
    }
}
