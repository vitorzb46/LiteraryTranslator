using LiteraryTranslator.Core.Models;
using LiteraryTranslator.ViewModels;
using System.Globalization;
using Xunit;

namespace LiteraryTranslator.Tests;

public class SegmentNoteViewModelTests
{
    [Fact]
    public void Meta_UsesTheInvariantDateFormat()
    {
        var note = new SegmentNote
        {
            Author = "A",
            CreatedAt = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero)
        };

        var viewModel = new SegmentNoteViewModel(note, _ => { }, _ => { });

        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            Assert.Equal("A · 08/12/2026 10:00", viewModel.Meta);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
