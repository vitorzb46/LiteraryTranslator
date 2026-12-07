using System.Text;

namespace LiteraryTranslator.Core.Services;

public sealed record ReplaceResult(string Text, int Replacements);

/// <summary>
/// S7-5/7: case-insensitive literal replacement used by "Substituir tudo".
/// </summary>
public static class ReplaceService
{
    public static ReplaceResult ReplaceAll(string? text, string? find, string? replace)
    {
        var source = text ?? string.Empty;
        var needle = find ?? string.Empty;
        if (needle.Length == 0)
        {
            return new ReplaceResult(source, 0);
        }

        var replacement = replace ?? string.Empty;
        var builder = new StringBuilder(source.Length);
        var index = 0;
        var count = 0;

        while (index < source.Length)
        {
            var found = source.IndexOf(needle, index, StringComparison.OrdinalIgnoreCase);
            if (found < 0)
            {
                builder.Append(source, index, source.Length - index);
                break;
            }

            builder.Append(source, index, found - index);
            builder.Append(replacement);
            index = found + needle.Length;
            count++;
        }

        return new ReplaceResult(builder.ToString(), count);
    }
}
