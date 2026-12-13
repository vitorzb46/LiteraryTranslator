using System.Text.RegularExpressions;
using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

/// <summary>
/// Splits imported text into segments, either by paragraph or by sentence.
/// The sentence splitter deliberately keeps abbreviations, decimals and ellipses
/// inside a segment so a segment is a sentence, not a fragment.
/// </summary>
public static class Segmenter
{
    private static readonly Regex ParagraphBreak = new(@"\r?\n[ \t]*\r?\n", RegexOptions.Compiled);

    private static readonly HashSet<string> Abbreviations = new(StringComparer.OrdinalIgnoreCase)
    {
        "sr", "sra", "srta", "dr", "dra", "prof", "profa", "eng", "exmo", "exma",
        "etc", "fig", "pág", "cap", "vol", "ed", "art", "op", "obs", "aprox",
        "st", "sta", "mr", "mrs", "ms", "rev", "gen", "col", "ltda", "cia", "jr"
    };

    public static IReadOnlyList<string> Split(string text, SegmentationMode mode)
        => mode == SegmentationMode.Sentences ? SplitSentences(text) : SplitParagraphs(text);

    /// <summary>
    /// Same output as <see cref="Split"/>, plus the paragraph index each piece came from. The
    /// sentence splitter runs per paragraph so the index survives and inline tags are rebalanced
    /// inside a paragraph.
    /// </summary>
    public static IReadOnlyList<(string Text, int Paragraph)> SplitWithParagraphs(
        string text,
        SegmentationMode mode)
    {
        var paragraphs = SplitParagraphs(text);
        var parts = new List<(string Text, int Paragraph)>();
        for (var index = 0; index < paragraphs.Count; index++)
        {
            if (mode == SegmentationMode.Sentences)
            {
                foreach (var sentence in SplitSentences(paragraphs[index]))
                {
                    parts.Add((sentence, index));
                }
            }
            else
            {
                parts.Add((paragraphs[index], index));
            }
        }

        return parts;
    }

    public static IReadOnlyList<string> SplitParagraphs(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Array.Empty<string>();
        }

        return ParagraphBreak.Split(text)
            .Select(part => part.Trim())
            .Where(part => part.Length > 0)
            .ToList();
    }

    public static IReadOnlyList<string> SplitSentences(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Array.Empty<string>();
        }

        var normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
        var sentences = new List<string>();
        var start = 0;
        var index = 0;

        while (index < normalized.Length)
        {
            var current = normalized[index];
            var isTerminator = current is '.' or '!' or '?';
            if (isTerminator && IsSentenceBoundary(normalized, index))
            {
                var end = index + 1;
                while (end < normalized.Length && normalized[end] is '!' or '?')
                {
                    end++;
                }

                var sentence = normalized[start..end].Trim();
                if (sentence.Length > 0)
                {
                    sentences.Add(sentence);
                }

                start = end;
                index = end;
                continue;
            }

            index++;
        }

        var tail = normalized[start..].Trim();
        if (tail.Length > 0)
        {
            sentences.Add(tail);
        }

        return RebalanceTags(sentences);
    }

    /// <summary>
    /// A sentence may end inside an inline tag (<c>&lt;i&gt;sim.&lt;/i&gt;</c>). Rebalance the split
    /// pieces so each segment keeps its tags paired: close the open tags at the end of one piece and
    /// reopen them at the start of the next.
    /// </summary>
    private static IReadOnlyList<string> RebalanceTags(List<string> pieces)
    {
        for (var i = 0; i < pieces.Count - 1; i++)
        {
            var current = pieces[i];
            var opens = OpenTags(current);
            if (opens.Count == 0)
            {
                continue;
            }

            var next = pieces[i + 1];
            var consumed = 0;

            // Prefer moving the closing tags that the split left at the start of the next piece.
            while (opens.Count > 0)
            {
                var rest = next[consumed..].TrimStart();
                if (!rest.StartsWith("</", StringComparison.Ordinal))
                {
                    break;
                }

                var close = rest.IndexOf('>');
                if (close < 0)
                {
                    break;
                }

                var name = rest[2..close].Trim().ToLowerInvariant();
                if (opens[^1] != name)
                {
                    break;
                }

                var leading = next.Length - consumed - rest.Length;
                consumed += leading + close + 1;
                current += $"</{name}>";
                opens.RemoveAt(opens.Count - 1);
            }

            if (opens.Count > 0)
            {
                current += string.Concat(opens.AsEnumerable().Reverse().Select(tag => $"</{tag}>"));
                next = string.Concat(opens.Select(tag => $"<{tag}>")) + next[consumed..];
            }
            else
            {
                next = next[consumed..];
            }

            pieces[i] = current;
            pieces[i + 1] = next;
        }

        return pieces
            .Select(piece => piece.Trim())
            .Where(piece => piece.Length > 0)
            .ToList();
    }

    private static List<string> OpenTags(string text)
    {
        var stack = new List<string>();
        var index = 0;
        while (index < text.Length)
        {
            if (text[index] != '<')
            {
                index++;
                continue;
            }

            var close = text.IndexOf('>', index + 1);
            if (close < 0)
            {
                break;
            }

            var token = text[(index + 1)..close];
            var closing = token.StartsWith('/');
            var name = (closing ? token[1..] : token).Trim().ToLowerInvariant();
            if (name is "b" or "i" or "u")
            {
                if (closing)
                {
                    if (stack.Count > 0 && stack[^1] == name)
                    {
                        stack.RemoveAt(stack.Count - 1);
                    }
                }
                else
                {
                    stack.Add(name);
                }
            }

            index = close + 1;
        }

        return stack;
    }

    private static bool IsSentenceBoundary(string text, int index)
    {
        if (text[index] != '.')
        {
            return true;
        }

        // A run of dots (ellipsis) is not a boundary.
        if ((index + 1 < text.Length && text[index + 1] == '.') ||
            (index > 0 && text[index - 1] == '.'))
        {
            return false;
        }

        // A decimal number: digit . digit.
        if (index > 0 && index + 1 < text.Length &&
            char.IsDigit(text[index - 1]) && char.IsDigit(text[index + 1]))
        {
            return false;
        }

        // A known abbreviation right before the dot.
        var word = PrecedingWord(text, index);
        return word.Length == 0 || !Abbreviations.Contains(word);
    }

    private static string PrecedingWord(string text, int dotIndex)
    {
        var start = dotIndex;
        while (start > 0 && (char.IsLetter(text[start - 1]) || text[start - 1] is 'ª' or 'º'))
        {
            start--;
        }

        return text[start..dotIndex].Trim();
    }
}
