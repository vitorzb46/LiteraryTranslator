using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class InlineTagsTests
{
    [Fact]
    public void Wrap_AddsThePairAndPlacesTheCaretAfterIt()
    {
        var result = InlineTags.Wrap("hello world", 6, 5, InlineTags.Bold);

        Assert.Equal("hello <b>world</b>", result.Text);
        Assert.Equal(6 + 3 + 5, result.Caret);
    }

    [Fact]
    public void Wrap_OnInnerSelectionRemovesTheEnclosingTags()
    {
        var result = InlineTags.Wrap("a <b>mundo</b> c", 5, 5, InlineTags.Bold);

        Assert.Equal("a mundo c", result.Text);
        Assert.Equal(2, result.Caret);
    }

    [Fact]
    public void Wrap_OnAnAlreadyWrappedSelectionRemovesTheTags()
    {
        var result = InlineTags.Wrap("a <i>b</i> c", 2, 8, InlineTags.Italic);

        Assert.Equal("a b c", result.Text);
        Assert.Equal(3, result.Caret);
    }

    [Fact]
    public void Wrap_WithNoSelectionInsertsAnEmptyPair()
    {
        var result = InlineTags.Wrap("abc", 1, 0, InlineTags.Underline);

        Assert.Equal("a<u></u>bc", result.Text);
        Assert.Equal(4, result.Caret);
    }

    [Fact]
    public void Validate_AcceptsPairedAndNestedTags()
    {
        Assert.True(InlineTags.IsValid("<b>x<i>y</i></b>"));
    }

    [Fact]
    public void Validate_RejectsUnpairedAndCrossedTags()
    {
        Assert.Equal(new InlineTagError(0, "b", "<b> sem fechamento"), Assert.Single(InlineTags.Validate("<b>x")));
        Assert.Equal(new InlineTagError(8, "b", "</b> cruza <i>"), InlineTags.Validate("<b>x<i>y</b></i>")[0]);
    }

    [Fact]
    public void Validate_IgnoresEscapedAngleBrackets()
    {
        Assert.True(InlineTags.IsValid("1 &lt; 2 &gt; 0"));
    }

    [Fact]
    public void Strip_RemovesTagsAndUnescapes()
    {
        Assert.Equal("1 < 2", InlineTags.Strip("1 &lt; <b>2</b>"));
    }

    [Fact]
    public void Escape_RoundTripsLiteralAngleBrackets()
    {
        Assert.Equal("&lt; &amp; <b> 1 < 2 > 0", InlineTags.Unescape(InlineTags.Escape("&lt; &amp; <b> 1 < 2 > 0")));
        Assert.DoesNotContain("<", InlineTags.Escape("&lt; &amp; <b> 1 < 2 > 0"));

        var escaped = InlineTags.Escape("a < b > c");
        Assert.Equal("a &lt; b &gt; c", escaped);
        Assert.Equal("a < b > c", InlineTags.Unescape(escaped));
    }
}
