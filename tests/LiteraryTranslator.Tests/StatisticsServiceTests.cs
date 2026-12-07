using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class StatisticsServiceTests
{
    private static Segment Make(int ordinal, SegmentStatus status, string source, string target = "")
        => new() { Id = ordinal + 1, Ordinal = ordinal, Source = source, Target = target, Status = status };

    [Fact]
    public void Calculate_CountsWordsAndCharactersWithoutTags()
    {
        var statistics = StatisticsService.Calculate(new[]
        {
            Make(0, SegmentStatus.Translated, "Hello <b>world</b>", "Olá <b>mundo</b>")
        });

        Assert.Equal(1, statistics.TotalSegments);
        Assert.Equal(1, statistics.TranslatedSegments);
        Assert.Equal(100, statistics.PercentTranslated);
        Assert.Equal(2, statistics.SourceWords);
        Assert.Equal(2, statistics.TargetWords);
        Assert.Equal(9, statistics.TargetCharacters);
    }

    [Fact]
    public void Calculate_FloorsTheTranslatedPercentage()
    {
        var ten = Enumerable.Range(0, 10)
            .Select(index => Make(
                index,
                index < 6 ? SegmentStatus.Translated : index == 6 ? SegmentStatus.Approved : SegmentStatus.Draft,
                "x"))
            .ToArray();
        Assert.Equal(70, StatisticsService.Calculate(ten).PercentTranslated);

        var threeOfSeven = Enumerable.Range(0, 7)
            .Select(index => Make(index, index < 3 ? SegmentStatus.Translated : SegmentStatus.Draft, "x"))
            .ToArray();
        Assert.Equal(42, StatisticsService.Calculate(threeOfSeven).PercentTranslated);
    }

    [Fact]
    public void Calculate_UnescapesLiteralAngleBrackets()
    {
        var statistics = StatisticsService.Calculate(new[]
        {
            Make(0, SegmentStatus.Empty, "a &lt; b &gt; c")
        });

        Assert.Equal(5, statistics.SourceWords);
        Assert.Equal(9, statistics.SourceCharacters);
    }

    [Fact]
    public void Calculate_WithNoSegments_ReturnsZeros()
    {
        var statistics = StatisticsService.Calculate([]);

        Assert.Equal(0, statistics.TotalSegments);
        Assert.Equal(0, statistics.TranslatedSegments);
        Assert.Equal(0, statistics.PercentTranslated);
    }
}
