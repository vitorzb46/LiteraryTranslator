using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class SegmentEditingTests
{
    [Fact]
    public void EmptyText_BecomesEmpty()
    {
        Assert.Equal(SegmentStatus.Empty, SegmentEditing.StatusForText("   ", SegmentStatus.Draft));
    }

    [Fact]
    public void TextFromEmpty_BecomesDraft()
    {
        Assert.Equal(SegmentStatus.Draft, SegmentEditing.StatusForText("Olá", SegmentStatus.Empty));
    }

    [Fact]
    public void EditingATranslatedSegment_ReturnsItToDraft()
    {
        Assert.Equal(SegmentStatus.Draft, SegmentEditing.StatusForText("Olá", SegmentStatus.Translated));
    }

    [Fact]
    public void ExplicitStatusIsPreservedWhileTextRemains()
    {
        Assert.Equal(SegmentStatus.Approved, SegmentEditing.StatusForText("Olá", SegmentStatus.Approved));
    }
}
