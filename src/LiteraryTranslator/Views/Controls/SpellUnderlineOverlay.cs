using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using LiteraryTranslator.Core.Services;

namespace LiteraryTranslator.Views.Controls;

/// <summary>
/// S8-1/3: draws the Hunspell underlines above the TextBox template (an overlay, so the focused
/// border cannot hide them) and re-renders whenever the target's layout changes (scroll, text, size).
/// </summary>
public sealed class SpellUnderlineOverlay : Control
{
    public static readonly StyledProperty<SpellCheckTextBox?> TargetProperty =
        AvaloniaProperty.Register<SpellUnderlineOverlay, SpellCheckTextBox?>(nameof(Target));

    public static readonly StyledProperty<IReadOnlyList<SpellError>?> SpellErrorsProperty =
        AvaloniaProperty.Register<SpellUnderlineOverlay, IReadOnlyList<SpellError>?>(nameof(SpellErrors));

    private static readonly Pen ErrorPen = new(new SolidColorBrush(Color.FromRgb(0xD3, 0x2F, 0x2F)), 1);

    private SpellCheckTextBox? _target;
    private Point? _lastOrigin;
    private Size _lastSize;

    static SpellUnderlineOverlay()
    {
        AffectsRender<SpellUnderlineOverlay>(TargetProperty, SpellErrorsProperty);
    }

    public SpellCheckTextBox? Target
    {
        get => GetValue(TargetProperty);
        set => SetValue(TargetProperty, value);
    }

    public IReadOnlyList<SpellError>? SpellErrors
    {
        get => GetValue(SpellErrorsProperty);
        set => SetValue(SpellErrorsProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != TargetProperty)
        {
            return;
        }

        if (_target is not null)
        {
            _target.LayoutUpdated -= OnTargetLayoutUpdated;
        }

        _target = change.GetNewValue<SpellCheckTextBox?>();
        if (_target is not null)
        {
            _target.LayoutUpdated += OnTargetLayoutUpdated;
        }

        InvalidateVisual();
    }

    private void OnTargetLayoutUpdated(object? sender, EventArgs e)
    {
        if (_target?.PresenterForOverlay is not { } presenter ||
            presenter.TranslatePoint(default, this) is not { } origin)
        {
            return;
        }

        // Text changes invalidate through SpellErrors; layout updates only matter when the
        // presenter moves (scroll) or the overlay resizes.
        if (origin != _lastOrigin || Bounds.Size != _lastSize)
        {
            _lastOrigin = origin;
            _lastSize = Bounds.Size;
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        var target = Target;
        var errors = SpellErrors;
        var presenter = target?.PresenterForOverlay;
        if (target is null || errors is null || errors.Count == 0 || presenter?.TextLayout is not { } layout)
        {
            return;
        }

        if (presenter.TranslatePoint(default, this) is not { } origin)
        {
            return;
        }

        var length = target.Text?.Length ?? 0;
        using (context.PushClip(new Rect(Bounds.Size)))
        {
            foreach (var error in errors)
            {
                for (var index = error.Start; index < error.Start + error.Length && index < length; index++)
                {
                    var rect = layout.HitTestTextPosition(index);
                    var y = origin.Y + rect.Bottom - 1;
                    context.DrawLine(ErrorPen, new Point(origin.X + rect.X, y), new Point(origin.X + rect.Right, y));
                }
            }
        }
    }
}
