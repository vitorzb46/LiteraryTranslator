using System.Text;
using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

public sealed record PromptZones(string StablePrefix, string VariableSuffix);

/// <summary>
/// S4-17..20: the prompt has a stable prefix (system prompt + glossary + fixed context + style) and
/// a variable suffix (the current segment). The prefix is deterministic, so consecutive calls with
/// the same project/model keep it byte-identical and providers can reuse their prompt cache.
/// </summary>
public static class PromptBuilder
{
    /// <summary>Keeps the stable prefix bounded; the first entries in ordinal order are kept.</summary>
    public const int MaxGlossaryEntries = 150;

    public static PromptZones Build(
        Project project,
        IReadOnlyList<GlossaryEntry> glossary,
        string sourceSegment,
        string? additionalContext = null)
    {
        var prefix = new StringBuilder();
        prefix.AppendLine("You are a literary translator.");
        prefix.AppendLine($"Translate from {project.SourceLanguage} to {project.TargetLanguage}.");
        prefix.AppendLine("Preserve the author's style, tone, register and punctuation.");
        prefix.AppendLine("Do not add explanations; return only the translation.");

        if (!string.IsNullOrWhiteSpace(project.FixedContext))
        {
            prefix.AppendLine($"Work context: {project.FixedContext.Trim()}");
        }

        if (!string.IsNullOrWhiteSpace(additionalContext))
        {
            prefix.AppendLine($"Additional context: {additionalContext.Trim()}");
        }

        if (glossary.Count > 0)
        {
            var ordered = glossary.OrderBy(entry => entry.Source, StringComparer.Ordinal).ToList();
            prefix.AppendLine("Glossary (source → target):");
            foreach (var entry in ordered.Take(MaxGlossaryEntries))
            {
                prefix.AppendLine($"- {entry.Source} → {entry.Target}");
            }

            if (ordered.Count > MaxGlossaryEntries)
            {
                prefix.AppendLine($"(glossary truncated to the first {MaxGlossaryEntries} entries.)");
            }
        }

        var suffix = $"Segment: {sourceSegment}\nReturn only the translation.";
        return new PromptZones(prefix.ToString(), suffix);
    }
}
