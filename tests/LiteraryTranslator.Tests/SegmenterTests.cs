using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class SegmenterTests
{
    [Fact]
    public void Paragraphs_SplitsOnBlankLines()
    {
        var parts = Segmenter.Split("Parágrafo A\n\nParágrafo B", SegmentationMode.Paragraphs);

        Assert.Equal(2, parts.Count);
        Assert.Equal("Parágrafo A", parts[0]);
        Assert.Equal("Parágrafo B", parts[1]);
    }

    [Fact]
    public void SplitWithParagraphs_KeepsTheParagraphOfEachSentence()
    {
        var parts = Segmenter.SplitWithParagraphs(
            "Primeira frase. Segunda frase.\n\nTerceira frase.",
            SegmentationMode.Sentences);

        Assert.Equal(3, parts.Count);
        Assert.Equal("Primeira frase.", parts[0].Text);
        Assert.Equal(0, parts[0].Paragraph);
        Assert.Equal("Segunda frase.", parts[1].Text);
        Assert.Equal(0, parts[1].Paragraph);
        Assert.Equal("Terceira frase.", parts[2].Text);
        Assert.Equal(1, parts[2].Paragraph);
    }

    [Fact]
    public void Paragraphs_SingleSoftBreakStaysOneSegment()
    {
        var parts = Segmenter.Split("Linha 1\nLinha 2", SegmentationMode.Paragraphs);

        Assert.Single(parts);
        Assert.Equal("Linha 1\nLinha 2", parts[0]);
    }

    [Fact]
    public void Paragraphs_SingleParagraphStaysOne()
    {
        var parts = Segmenter.Split("Um único parágrafo.", SegmentationMode.Paragraphs);

        Assert.Single(parts);
    }

    [Fact]
    public void Paragraphs_WhitespaceOnlyYieldsNothing()
    {
        Assert.Empty(Segmenter.Split("   \n  ", SegmentationMode.Paragraphs));
    }

    [Fact]
    public void Sentences_SplitsOnPeriods()
    {
        var parts = Segmenter.Split("A primeira frase. A segunda frase.", SegmentationMode.Sentences);

        Assert.Equal(2, parts.Count);
        Assert.Equal("A primeira frase.", parts[0]);
        Assert.Equal("A segunda frase.", parts[1]);
    }

    [Fact]
    public void Sentences_KeepsAbbreviationInsideSentence()
    {
        var parts = Segmenter.Split("Sr. Silva chegou. Depois saiu.", SegmentationMode.Sentences);

        Assert.Equal(2, parts.Count);
        Assert.Equal("Sr. Silva chegou.", parts[0]);
        Assert.Equal("Depois saiu.", parts[1]);
    }

    [Fact]
    public void Sentences_KeepsDecimalInsideSentence()
    {
        var parts = Segmenter.Split("custou 3.14 reais.", SegmentationMode.Sentences);

        Assert.Single(parts);
    }

    [Fact]
    public void Sentences_QuestionExclamationEndOneSentence()
    {
        var parts = Segmenter.Split("O quê?!", SegmentationMode.Sentences);

        Assert.Single(parts);
        Assert.Equal("O quê?!", parts[0]);
    }

    [Fact]
    public void Sentences_WithoutFinalPunctuationYieldsOne()
    {
        var parts = Segmenter.Split("Fim do texto", SegmentationMode.Sentences);

        Assert.Single(parts);
        Assert.Equal("Fim do texto", parts[0]);
    }

    [Fact]
    public void Sentences_KeepInlineTagsBalanced()
    {
        var parts = Segmenter.Split("Ela disse <i>sim.</i> Depois saiu.", SegmentationMode.Sentences);

        Assert.Equal(2, parts.Count);
        Assert.All(parts, part => Assert.True(InlineTags.IsValid(part)));
        Assert.Equal("Ela disse <i>sim.</i>", parts[0]);
    }

    [Fact]
    public void Sentences_KeepWhollyItalicSentencesBalanced()
    {
        var parts = Segmenter.Split("<i>Frase um. Frase dois.</i>", SegmentationMode.Sentences);

        Assert.Equal(2, parts.Count);
        Assert.All(parts, part => Assert.True(InlineTags.IsValid(part)));
        Assert.Equal("<i>Frase um.</i>", parts[0]);
        Assert.Equal("<i>Frase dois.</i>", parts[1]);
    }
}
