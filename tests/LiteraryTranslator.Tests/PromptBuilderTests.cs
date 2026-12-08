using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class PromptBuilderTests
{
    private static Project Project() => new()
    {
        SourceLanguage = "en",
        TargetLanguage = "pt-BR",
        FixedContext = "A novel about the Wang family."
    };

    private static List<GlossaryEntry> Glossary() => new()
    {
        new() { Source = "moor", Target = "charneco" },
        new() { Source = "lord", Target = "senhor" }
    };

    [Fact]
    public void Prefix_IsStableAcrossSegments()
    {
        var project = Project();
        var glossary = Glossary();

        var first = PromptBuilder.Build(project, glossary, "First segment.");
        var second = PromptBuilder.Build(project, glossary, "Second segment.");

        Assert.Equal(first.StablePrefix, second.StablePrefix);
        Assert.NotEqual(first.VariableSuffix, second.VariableSuffix);
    }

    [Fact]
    public void Prefix_IsStableAcrossGlossaryOrder()
    {
        var project = Project();
        var glossary = Glossary();

        var first = PromptBuilder.Build(project, glossary, "Segment.");
        var second = PromptBuilder.Build(project, glossary.AsEnumerable().Reverse().ToList(), "Segment.");

        Assert.Equal(first.StablePrefix, second.StablePrefix);
    }

    [Fact]
    public void AdditionalContext_ChangesThePrefix()
    {
        var project = Project();
        var glossary = Glossary();

        var without = PromptBuilder.Build(project, glossary, "Segment.");
        var with = PromptBuilder.Build(project, glossary, "Segment.", "The narrator is unreliable.");

        Assert.NotEqual(without.StablePrefix, with.StablePrefix);
        Assert.Contains("unreliable", with.StablePrefix);
    }

    [Fact]
    public void UpdatedProjectContext_ChangesThePrefix()
    {
        var project = Project();
        var before = PromptBuilder.Build(project, Glossary(), "Segment.");

        project.FixedContext = "New context.";
        var after = PromptBuilder.Build(project, Glossary(), "Segment.");

        Assert.NotEqual(before.StablePrefix, after.StablePrefix);
        Assert.Contains("New context.", after.StablePrefix);
    }

    [Fact]
    public void Glossary_IsCappedAtTheFirst150Entries()
    {
        var entries = Enumerable.Range(0, 151)
            .Select(index => new GlossaryEntry { Source = $"term{index:D3}", Target = $"t{index:D3}" })
            .ToList();

        var prompt = PromptBuilder.Build(Project(), entries, "Segment.");

        Assert.Contains("- term000 → t000", prompt.StablePrefix);
        Assert.Contains("- term149 → t149", prompt.StablePrefix);
        Assert.DoesNotContain("- term150 → t150", prompt.StablePrefix);
        Assert.Contains("(glossary truncated to the first 150 entries.)", prompt.StablePrefix);
    }

    [Fact]
    public void Prefix_ContainsTheGlossaryAndFixedContext()
    {
        var prompt = PromptBuilder.Build(Project(), Glossary(), "Segment.");

        var expected = string.Join(Environment.NewLine, new[]
        {
            "You are a literary translator.",
            "Translate from en to pt-BR.",
            "Preserve the author's style, tone, register and punctuation.",
            "Do not add explanations; return only the translation.",
            "Work context: A novel about the Wang family.",
            "Glossary (source → target):",
            "- lord → senhor",
            "- moor → charneco",
        }) + Environment.NewLine;
        Assert.Equal(expected, prompt.StablePrefix);
        Assert.Equal("Segment: Segment.\nReturn only the translation.", prompt.VariableSuffix);
    }
}
