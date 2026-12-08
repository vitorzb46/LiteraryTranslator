using System.Text;

namespace LiteraryTranslator.Core.Services;

public sealed record InlineTagError(int Position, string Tag, string Reason);

public sealed record InlineTagWrapResult(string Text, int Caret);

public sealed record InlineRun(string Text, bool Bold, bool Italic, bool Underline);

/// <summary>
/// The inline formatting tags of AD-001: <c>&lt;b&gt;</c>, <c>&lt;i&gt;</c>, <c>&lt;u&gt;</c>.
/// Literal angle brackets in text are stored as <c>&amp;lt;</c>/<c>&amp;gt;</c>, so validation and
/// export can tell a tag from text.
/// </summary>
public static class InlineTags
{
    public const string Bold = "b";
    public const string Italic = "i";
    public const string Underline = "u";

    private static readonly string[] Known = { Bold, Italic, Underline };

    /// <summary>Wraps the selection in <c>&lt;tag&gt;…&lt;/tag&gt;</c>, or unwraps it when the selection is already wrapped.</summary>
    public static InlineTagWrapResult Wrap(string? text, int selectionStart, int selectionLength, string tag)
    {
        var source = text ?? string.Empty;
        var start = Math.Clamp(selectionStart, 0, source.Length);
        var length = Math.Clamp(selectionLength, 0, source.Length - start);
        var selected = source.Substring(start, length);
        var open = $"<{tag}>";
        var close = $"</{tag}>";

        if (selected.Length >= open.Length + close.Length &&
            selected.StartsWith(open, StringComparison.Ordinal) &&
            selected.EndsWith(close, StringComparison.Ordinal))
        {
            var inner = selected[open.Length..^close.Length];
            var unwrapped = source[..start] + inner + source[(start + length)..];
            return new InlineTagWrapResult(unwrapped, start + inner.Length);
        }

        // Selecting only the inner text of an existing pair (the natural case) toggles it off too.
        if (start >= open.Length &&
            source[..start].EndsWith(open, StringComparison.Ordinal) &&
            source[(start + length)..].StartsWith(close, StringComparison.Ordinal))
        {
            var unwrapped = source[..(start - open.Length)] + selected + source[(start + length + close.Length)..];
            return new InlineTagWrapResult(unwrapped, start - open.Length);
        }

        var wrapped = source[..start] + open + selected + close + source[(start + length)..];
        return new InlineTagWrapResult(wrapped, start + open.Length + selected.Length);
    }

    /// <summary>
    /// Escapes literal <c>&amp;</c>/<c>&lt;</c>/<c>&gt;</c> when text enters a segment. Escaping the
    /// ampersand first makes the encoding injective, so typed <c>&amp;lt;</c> survives a roundtrip.
    /// </summary>
    public static string Escape(string? text)
        => (text ?? string.Empty)
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;");

    public static string Unescape(string? text)
        => (text ?? string.Empty)
            .Replace("&lt;", "<")
            .Replace("&gt;", ">")
            .Replace("&amp;", "&");

    /// <summary>Returns every unpaired or crossed tag; empty means the segment can be exported.</summary>
    public static IReadOnlyList<InlineTagError> Validate(string? text)
    {
        var errors = new List<InlineTagError>();
        var stack = new Stack<(string Tag, int Position)>();
        var source = text ?? string.Empty;
        var index = 0;

        while (index < source.Length)
        {
            if (source[index] != '<')
            {
                index++;
                continue;
            }

            var close = source.IndexOf('>', index + 1);
            if (close < 0)
            {
                break;
            }

            var token = source[(index + 1)..close];
            var isClosing = token.StartsWith('/');
            var name = (isClosing ? token[1..] : token).Trim().ToLowerInvariant();

            if (!Known.Contains(name))
            {
                index = close + 1;
                continue;
            }

            if (!isClosing)
            {
                stack.Push((name, index));
            }
            else if (stack.Count == 0)
            {
                errors.Add(new InlineTagError(index, name, $"</{name}> sem abertura correspondente"));
            }
            else
            {
                var top = stack.Pop();
                if (top.Tag != name)
                {
                    errors.Add(new InlineTagError(index, name, $"</{name}> cruza <{top.Tag}>"));
                }
            }

            index = close + 1;
        }

        foreach (var open in stack)
        {
            errors.Add(new InlineTagError(open.Position, open.Tag, $"<{open.Tag}> sem fechamento"));
        }

        return errors;
    }

    public static bool IsValid(string? text) => Validate(text).Count == 0;

    /// <summary>Splits tagged text into formatted runs (for DOCX export).</summary>
    public static IReadOnlyList<InlineRun> ToRuns(string? text)
    {
        var runs = new List<InlineRun>();
        var source = text ?? string.Empty;
        var builder = new StringBuilder();
        var bold = 0;
        var italic = 0;
        var underline = 0;
        var index = 0;

        void Flush()
        {
            if (builder.Length == 0)
            {
                return;
            }

            runs.Add(new InlineRun(builder.ToString(), bold > 0, italic > 0, underline > 0));
            builder.Clear();
        }

        while (index < source.Length)
        {
            if (source[index] == '<')
            {
                var close = source.IndexOf('>', index + 1);
                if (close > 0)
                {
                    var token = source[(index + 1)..close];
                    var closing = token.StartsWith('/');
                    var name = (closing ? token[1..] : token).Trim().ToLowerInvariant();
                    if (name is Bold or Italic or Underline)
                    {
                        Flush();
                        var delta = closing ? -1 : 1;
                        if (name == Bold)
                        {
                            bold += delta;
                        }
                        else if (name == Italic)
                        {
                            italic += delta;
                        }
                        else
                        {
                            underline += delta;
                        }

                        index = close + 1;
                        continue;
                    }
                }
            }

            builder.Append(source[index]);
            index++;
        }

        Flush();
        return runs;
    }

    /// <summary>Removes the known tags and unescapes literal angle brackets (plain-text export).</summary>
    public static string Strip(string? text)
    {
        var source = text ?? string.Empty;
        var builder = new StringBuilder(source.Length);
        var index = 0;
        while (index < source.Length)
        {
            if (source[index] == '<')
            {
                var close = source.IndexOf('>', index + 1);
                if (close > 0)
                {
                    var token = source[(index + 1)..close].TrimStart('/').Trim().ToLowerInvariant();
                    if (Known.Contains(token))
                    {
                        index = close + 1;
                        continue;
                    }
                }
            }

            builder.Append(source[index]);
            index++;
        }

        return Unescape(builder.ToString());
    }
}
