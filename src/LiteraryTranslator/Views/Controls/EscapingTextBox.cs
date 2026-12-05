using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using LiteraryTranslator.Core.Services;

namespace LiteraryTranslator.Views.Controls;

/// <summary>
/// S2-13: literal <c>&lt;</c>/<c>&gt;</c> typed or pasted by the user are stored escaped, so they
/// never become formatting tags. Programmatic writes (toolbar, undo, TM "Usar") keep their real tags.
/// </summary>
public sealed class EscapingTextBox : TextBox
{
    // Without this, Avalonia styles the subclass by its own type and the Fluent TextBox
    // template (text presenter, caret, focus) is never applied.
    protected override Type StyleKeyOverride => typeof(TextBox);

    public EscapingTextBox()
    {
        PastingFromClipboard += OnPastingFromClipboard;
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        // Also covers multi-character input from an IME, not just a single keystroke.
        if (e.Text is { } input && (input.Contains('<') || input.Contains('>')))
        {
            Insert(InlineTags.Escape(input));
            e.Handled = true;
            return;
        }

        base.OnTextInput(e);
    }

    private async void OnPastingFromClipboard(object? sender, RoutedEventArgs e)
    {
        if (e is not PastingFromClipboardEventArgs { Clipboard: { } clipboard })
        {
            return;
        }

        e.Handled = true;
        try
        {
            var text = await clipboard.TryGetTextAsync();
            if (!string.IsNullOrEmpty(text))
            {
                Insert(InlineTags.Escape(text));
            }
        }
        catch
        {
            // The clipboard can be unavailable; the base paste would do nothing either.
        }
    }

    private void Insert(string value)
    {
        var text = Text ?? string.Empty;
        var start = Math.Clamp(SelectionStart, 0, text.Length);
        var end = Math.Clamp(SelectionEnd, start, text.Length);
        SetCurrentValue(TextProperty, text[..start] + value + text[end..]);
        CaretIndex = start + value.Length;
    }
}
