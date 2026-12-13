using Avalonia;
using Avalonia.Controls;

namespace LiteraryTranslator.Views.Controls;

/// <summary>
/// Three-slot toolbar: chapter selector, icon tools and editing actions. On wide windows the
/// three sit on one line; below <see cref="OneLineMinWidth"/> the chapter/icons keep row one and
/// the actions move to a second, full-width row instead of stacking one button per line.
/// </summary>
public sealed class ResponsiveToolbar : Panel
{
    private const double Gap = 6;

    public static readonly StyledProperty<double> OneLineMinWidthProperty =
        AvaloniaProperty.Register<ResponsiveToolbar, double>(nameof(OneLineMinWidth), 660);

    private bool _oneLine;

    public double OneLineMinWidth
    {
        get => GetValue(OneLineMinWidthProperty);
        set => SetValue(OneLineMinWidthProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count < 3)
        {
            return base.MeasureOverride(availableSize);
        }

        var chapter = Children[0];
        var icons = Children[1];
        var actions = Children[2];
        chapter.Measure(Size.Infinity);
        icons.Measure(Size.Infinity);
        actions.Measure(Size.Infinity);

        var oneLineWidth = chapter.DesiredSize.Width + Gap + icons.DesiredSize.Width +
                           Gap + actions.DesiredSize.Width;
        var oneLineHeight = Math.Max(
            chapter.DesiredSize.Height,
            Math.Max(icons.DesiredSize.Height, actions.DesiredSize.Height));

        if (double.IsInfinity(availableSize.Width))
        {
            _oneLine = true;
            return new Size(oneLineWidth, oneLineHeight);
        }

        _oneLine = availableSize.Width >= Math.Max(OneLineMinWidth, oneLineWidth);
        if (_oneLine)
        {
            return new Size(availableSize.Width, oneLineHeight);
        }

        actions.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        var firstRowHeight = Math.Max(chapter.DesiredSize.Height, icons.DesiredSize.Height);
        return new Size(availableSize.Width, firstRowHeight + Gap + actions.DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children.Count < 3)
        {
            return base.ArrangeOverride(finalSize);
        }

        var chapter = Children[0];
        var icons = Children[1];
        var actions = Children[2];

        if (_oneLine)
        {
            var actionsWidth = actions.DesiredSize.Width;
            var iconsWidth = icons.DesiredSize.Width;
            var actionsX = Math.Max(0, finalSize.Width - actionsWidth);
            var iconsX = Math.Max(0, actionsX - Gap - iconsWidth);

            chapter.Arrange(new Rect(0, 0, chapter.DesiredSize.Width, finalSize.Height));
            icons.Arrange(new Rect(iconsX, 0, iconsWidth, finalSize.Height));
            actions.Arrange(new Rect(actionsX, 0, actionsWidth, finalSize.Height));
            return finalSize;
        }

        var firstRowHeight = Math.Max(chapter.DesiredSize.Height, icons.DesiredSize.Height);
        chapter.Arrange(new Rect(0, 0, chapter.DesiredSize.Width, firstRowHeight));
        icons.Arrange(new Rect(
            Math.Max(0, finalSize.Width - icons.DesiredSize.Width),
            0,
            icons.DesiredSize.Width,
            firstRowHeight));

        actions.Arrange(new Rect(
            Math.Max(0, finalSize.Width - actions.DesiredSize.Width),
            firstRowHeight + Gap,
            actions.DesiredSize.Width,
            actions.DesiredSize.Height));
        return finalSize;
    }
}
