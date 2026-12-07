using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class SearchServiceTests
{
    private static Segment Make(int ordinal, string source, string target = "")
        => new() { Id = ordinal + 1, Ordinal = ordinal, Source = source, Target = target };

    [Fact]
    public void Search_IsCaseInsensitiveAndFindsSubstrings()
    {
        var segments = new[]
        {
            Make(0, "Maria was here", "Maria estava aqui"),
            Make(1, "amar o mar", "amar o mar")
        };

        var hits = SearchService.Search(segments, "MAR");

        Assert.Equal(6, hits.Count);
        Assert.All(hits, hit =>
            Assert.Equal("mar", hit.Context.Substring(hit.ContextMatchIndex, hit.MatchLength), StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void Search_UsesSixtyCharactersOfContextOnEachSide()
    {
        var before = new string('a', 100);
        var after = new string('b', 100);
        var segments = new[] { Make(0, before + "NEEDLE" + after) };

        var hit = Assert.Single(SearchService.Search(segments, "needle"));

        Assert.StartsWith("…", hit.Context);
        Assert.EndsWith("…", hit.Context);
        Assert.Equal("NEEDLE", hit.Context.Substring(hit.ContextMatchIndex, hit.MatchLength));
        Assert.Equal(1 + 60 + 6 + 60 + 1, hit.Context.Length);
        Assert.Equal(61, hit.ContextMatchIndex);
        Assert.Equal(100, hit.MatchIndex);
    }

    [Fact]
    public void Search_OrdersBySegmentThenOriginalThenTarget()
    {
        var segments = new[] { Make(0, "x", "x"), Make(1, "x", "x") };

        var hits = SearchService.Search(segments, "x");

        Assert.Equal(new[] { "original", "traduzido", "original", "traduzido" }, hits.Select(hit => hit.Field));
        Assert.Equal(new[] { 0, 0, 1, 1 }, hits.Select(hit => hit.Ordinal));
    }

    [Fact]
    public void Search_ReturnsEveryOccurrenceAndIgnoresAnEmptyTerm()
    {
        Assert.Equal(2, SearchService.Search(new[] { Make(0, "mar mar") }, "mar").Count);
        Assert.Empty(SearchService.Search(new[] { Make(0, "mar") }, "  "));
    }
}
