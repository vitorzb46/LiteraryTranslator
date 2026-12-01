using System.Text;

namespace LiteraryTranslator.Core.Services;

/// <summary>
/// Similarity primitives shared by the translation memory (N-Gram + Levenshtein fallback,
/// AD-006/AD-009) and the dictionary matcher (Jaro-Winkler).
/// </summary>
public static class TextSimilarity
{
    /// <summary>
    /// Lower-cases the text, turns every non letter/digit into a single space and trims it,
    /// so punctuation and casing cannot depress a score.
    /// </summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        var lastWasSpace = false;
        foreach (var ch in text.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch))
            {
                builder.Append(ch);
                lastWasSpace = false;
            }
            else if (!lastWasSpace)
            {
                builder.Append(' ');
                lastWasSpace = true;
            }
        }

        return builder.ToString().Trim();
    }

    /// <summary>Jaccard similarity over the n-gram multisets of both texts.</summary>
    public static double Jaccard(string? left, string? right, int n = 3)
    {
        var leftGrams = Grams(Normalize(left), n);
        var rightGrams = Grams(Normalize(right), n);
        if (leftGrams.Count == 0 || rightGrams.Count == 0)
        {
            return 0;
        }

        var shared = 0;
        foreach (var pair in leftGrams)
        {
            if (rightGrams.TryGetValue(pair.Key, out var other))
            {
                shared += Math.Min(pair.Value, other);
            }
        }

        var union = leftGrams.Values.Sum() + rightGrams.Values.Sum() - shared;
        return union == 0 ? 0 : (double)shared / union;
    }

    /// <summary>Levenshtein distance normalised to 0..1 (1 = identical).</summary>
    public static double LevenshteinNormalized(string? left, string? right)
    {
        var a = Normalize(left);
        var b = Normalize(right);
        if (a.Length == 0 && b.Length == 0)
        {
            return 1;
        }

        if (a.Length == 0 || b.Length == 0)
        {
            return 0;
        }

        var distance = Levenshtein(a, b);
        return 1.0 - (double)distance / Math.Max(a.Length, b.Length);
    }

    /// <summary>Jaro-Winkler similarity, used for dictionary term suggestions.</summary>
    public static double JaroWinkler(string? left, string? right)
    {
        var a = Normalize(left);
        var b = Normalize(right);
        if (a.Length == 0 && b.Length == 0)
        {
            return 1;
        }

        if (a.Length == 0 || b.Length == 0)
        {
            return 0;
        }

        var jaro = Jaro(a, b);
        var prefix = 0;
        var limit = Math.Min(4, Math.Min(a.Length, b.Length));
        while (prefix < limit && a[prefix] == b[prefix])
        {
            prefix++;
        }

        return jaro + prefix * 0.1 * (1 - jaro);
    }

    /// <summary>Combined fuzzy score: the better of Jaccard and normalised Levenshtein.</summary>
    public static double Score(string? left, string? right) =>
        Math.Max(Jaccard(left, right), LevenshteinNormalized(left, right));

    private static Dictionary<string, int> Grams(string text, int n)
    {
        var grams = new Dictionary<string, int>(StringComparer.Ordinal);
        if (text.Length == 0)
        {
            return grams;
        }

        if (text.Length < n)
        {
            grams[text] = 1;
            return grams;
        }

        for (var i = 0; i + n <= text.Length; i++)
        {
            var gram = text.Substring(i, n);
            grams[gram] = grams.TryGetValue(gram, out var count) ? count + 1 : 1;
        }

        return grams;
    }

    private static int Levenshtein(string a, string b)
    {
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
        {
            previous[j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }

    private static double Jaro(string a, string b)
    {
        var matchDistance = Math.Max(a.Length, b.Length) / 2 - 1;
        if (matchDistance < 0)
        {
            matchDistance = 0;
        }

        var aMatches = new bool[a.Length];
        var bMatches = new bool[b.Length];
        var matches = 0;

        for (var i = 0; i < a.Length; i++)
        {
            var start = Math.Max(0, i - matchDistance);
            var end = Math.Min(i + matchDistance + 1, b.Length);
            for (var j = start; j < end; j++)
            {
                if (bMatches[j] || a[i] != b[j])
                {
                    continue;
                }

                aMatches[i] = true;
                bMatches[j] = true;
                matches++;
                break;
            }
        }

        if (matches == 0)
        {
            return 0;
        }

        var transpositions = 0;
        var k = 0;
        for (var i = 0; i < a.Length; i++)
        {
            if (!aMatches[i])
            {
                continue;
            }

            while (!bMatches[k])
            {
                k++;
            }

            if (a[i] != b[k])
            {
                transpositions++;
            }

            k++;
        }

        var m = (double)matches;
        return (m / a.Length + m / b.Length + (m - transpositions / 2.0) / m) / 3.0;
    }
}
