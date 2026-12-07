using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class ReplaceServiceTests
{
    [Fact]
    public void ReplaceAll_IsCaseInsensitiveAndCountsEveryMatch()
    {
        var result = ReplaceService.ReplaceAll("Maria mar", "mar", "x");

        Assert.Equal("xia x", result.Text);
        Assert.Equal(2, result.Replacements);
    }

    [Fact]
    public void ReplaceAll_WithAnEmptyFind_DoesNothing()
    {
        var result = ReplaceService.ReplaceAll("Maria", "  ", "x");

        Assert.Equal("Maria", result.Text);
        Assert.Equal(0, result.Replacements);
    }

    [Fact]
    public void ReplaceAll_RemovesMatchesWhenTheReplacementIsEmpty()
    {
        var result = ReplaceService.ReplaceAll("abc abc", "abc", "");

        Assert.Equal(" ", result.Text);
        Assert.Equal(2, result.Replacements);
    }
}
