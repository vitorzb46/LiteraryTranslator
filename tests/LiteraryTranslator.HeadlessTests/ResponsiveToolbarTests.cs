using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using LiteraryTranslator.Views.Controls;
using Xunit;

namespace LiteraryTranslator.HeadlessTests;

public class ResponsiveToolbarTests
{
    private static ResponsiveToolbar CreateBar()
    {
        var bar = new ResponsiveToolbar { OneLineMinWidth = 400 };
        for (var index = 0; index < 3; index++)
        {
            bar.Children.Add(new Border { Width = 100, Height = 20 });
        }

        return bar;
    }

    [AvaloniaFact]
    public void WideWindow_KeepsTheToolbarOnOneLine()
    {
        var bar = CreateBar();

        bar.Measure(new Size(500, 100));
        bar.Arrange(new Rect(0, 0, 500, bar.DesiredSize.Height));

        Assert.Equal(20, bar.DesiredSize.Height);
        Assert.Equal(0, ((Control)bar.Children[2]).Bounds.Y);
        Assert.Equal(400, ((Control)bar.Children[2]).Bounds.X);
    }

    [AvaloniaFact]
    public void NarrowWindow_PutsTheActionsOnASecondRow()
    {
        var bar = CreateBar();

        bar.Measure(new Size(250, 100));
        bar.Arrange(new Rect(0, 0, 250, bar.DesiredSize.Height));

        Assert.Equal(46, bar.DesiredSize.Height);
        Assert.Equal(0, ((Control)bar.Children[0]).Bounds.Y);
        Assert.Equal(0, ((Control)bar.Children[1]).Bounds.Y);
        Assert.Equal(26, ((Control)bar.Children[2]).Bounds.Y);
        Assert.Equal(150, ((Control)bar.Children[2]).Bounds.X);
    }
}
