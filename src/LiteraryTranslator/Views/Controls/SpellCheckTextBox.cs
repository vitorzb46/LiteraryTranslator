using Avalonia;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using LiteraryTranslator.Core.Services;

namespace LiteraryTranslator.Views.Controls;

/// <summary>
/// S8-1/3: red underlines for the Hunspell errors and the word under the caret for the context menu.
/// The underline is drawn by the TextBox over its text presenter, so it follows wrapping and scroll.
/// </summary>
public sealed class SpellCheckTextBox : EscapingTextBox
{
    public static readonly StyledProperty<IReadOnlyList<SpellError>?> SpellErrorsProperty =
        AvaloniaProperty.Register<SpellCheckTextBox, IReadOnlyList<SpellError>?>(nameof(SpellErrors));

    private static readonly Pen ErrorPen = new(new SolidColorBrush(Color.FromRgb(0xD3, 0x2F, 0x2F)), 1);

    private TextPresenter? _presenter;

    static SpellCheckTextBox()
    {
        AffectsRender<SpellCheckTextBox>(SpellErrorsProperty);
    }

    public IReadOnlyList<SpellError>? SpellErrors
    {
        get => GetValue(SpellErrorsProperty);
        set => SetValue(SpellErrorsProperty, value);
    }

    public SpellError? ErrorAtCaret => SpellErrors?.FirstOrDefault(error =>
        CaretIndex >= error.Start && CaretIndex <= error.Start + error.Length);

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
            foreach (var error in SpellErrors ?? [])
            {
                var found = false;
                for (var index = error.Start; index < error.Start + error.Length && index < (Text?.Length ?? 0); index++)
                {
                    if (layout.HitTestTextPosition(index).Contains(local))
                    {
                        CaretIndex = index;
                        found = true;
                        break;
                    }
                }

                if (found)
                {
                    break;
                }
            }
        }

        base.OnPointerPressed(e);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var errors = SpellErrors;
        if (errors is null || errors.Count == 0 || _presenter?.TextLayout is not { } layout)
        {
            return;
        }

        if (_presenter.TranslatePoint(default, this) is not { } offset)
        {
            return;
        }

        var length = Text?.Length ?? 0;
        using (context.PushClip(new Rect(Bounds.Size)))
        {
            foreach (var error in errors)
            {
                for (var index = error.Start; index < error.Start + error.Length && index < length; index++)
                {
                    var rect = layout.HitTestTextPosition(index);
                    var y = offset.Y + rect.Bottom - 1;
                    context.DrawLine(
                        ErrorPen,
                        new Point(offset.X + rect.X, y),
                        new Point(offset.X + rect.Right, y));
                }
            }
        }
    }

    public void ReplaceWord(SpellError error, string replacement)
    {
        var text = Text ?? string.Empty;
        if (error.Start < 0 || error.Start + error.Length > text.Length)
        {
            return;
        }

        Text = text[..error.Start] + replacement + text[(error.Start + error.Length)..];
        CaretIndex = error.Start + replacement.Length;
    }
}
