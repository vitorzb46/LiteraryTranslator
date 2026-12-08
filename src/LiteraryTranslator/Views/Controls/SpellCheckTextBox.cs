using Avalonia;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using LiteraryTranslator.Core.Services;

namespace LiteraryTranslator.Views.Controls;

/// <summary>
/// S8-1/3: the word under the caret for the context menu. The red underlines are drawn by
/// <see cref="SpellUnderlineOverlay"/> above the template, so the focused border cannot hide them.
/// </summary>
public sealed class SpellCheckTextBox : EscapingTextBox
{
    public static readonly StyledProperty<IReadOnlyList<SpellError>?> SpellErrorsProperty =
        AvaloniaProperty.Register<SpellCheckTextBox, IReadOnlyList<SpellError>?>(nameof(SpellErrors));

    private TextPresenter? _presenter;
    private bool _contextMenuOnError;

    public IReadOnlyList<SpellError>? SpellErrors
    {
        get => GetValue(SpellErrorsProperty);
        set => SetValue(SpellErrorsProperty, value);
    }

    public SpellError? ErrorAtCaret => _contextMenuOnError
        ? SpellErrors?.FirstOrDefault(error => CaretIndex >= error.Start && CaretIndex < error.Start + error.Length)
        : null;

    internal TextPresenter? PresenterForOverlay => _presenter;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _presenter = e.NameScope.Find("PART_TextPresenter") as TextPresenter
                     ?? this.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed &&
            _presenter?.TextLayout is { } layout &&
            _presenter.TranslatePoint(default, this) is { } offset)
        {
            var position = e.GetPosition(this);
            var local = new Point(position.X - offset.X, position.Y - offset.Y);
            _contextMenuOnError = false;
            foreach (var error in SpellErrors ?? [])
            {
                for (var index = error.Start; index < error.Start + error.Length && index < (Text?.Length ?? 0); index++)
                {
                    if (layout.HitTestTextPosition(index).Contains(local))
                    {
                        CaretIndex = index;
                        _contextMenuOnError = true;
                        break;
                    }
                }

                if (_contextMenuOnError)
                {
                    break;
                }
            }
        }

        base.OnPointerPressed(e);
    }

    public void ReplaceWord(SpellError error, string replacement)
    {
        var text = Text ?? string.Empty;
        if (error.Start < 0 || error.Start + error.Length > text.Length)
        {
            return;
        }

        if (!string.Equals(
                text.Substring(error.Start, error.Length),
                error.Word,
                StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        SetCurrentValue(TextProperty, text[..error.Start] + replacement + text[(error.Start + error.Length)..]);
        CaretIndex = error.Start + replacement.Length;
    }
}
