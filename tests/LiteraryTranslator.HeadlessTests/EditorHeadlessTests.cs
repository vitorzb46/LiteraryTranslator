using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using LiteraryTranslator.ViewModels;
using LiteraryTranslator.Views;
using LiteraryTranslator.Views.Controls;
using Xunit;

namespace LiteraryTranslator.HeadlessTests;

public class EditorHeadlessTests
{
    [AvaloniaFact]
    public void AltDown_MovesToTheNextSegment()
    {
        using var test = new TestDatabase();
        var shell = new MainWindowViewModel(test.Db);
        var project = CreateProject(shell);
        var editor = new EditorViewModel(shell, project);
        var view = new EditorView { DataContext = editor };
        var window = new Window { Content = view, Width = 900, Height = 700 };
        window.Show();
        window.UpdateLayout();

        var target = view.FindControl<SpellCheckTextBox>("TargetBox")!;
        target.Focus();
        window.KeyPress(Key.Down, RawInputModifiers.Alt, PhysicalKey.ArrowDown, null);

        Assert.Equal(2, editor.CurrentSegmentNumber);
        window.Close();
        editor.Dispose();
    }

    [AvaloniaFact]
    public void AltDown_DoesNotMoveWhileBusy()
    {
        using var test = new TestDatabase();
        var shell = new MainWindowViewModel(test.Db);
        var project = CreateProject(shell);
        var editor = new EditorViewModel(shell, project);
        var view = new EditorView { DataContext = editor };
        var window = new Window { Content = view, Width = 900, Height = 700 };
        window.Show();
        window.UpdateLayout();

        var target = view.FindControl<SpellCheckTextBox>("TargetBox")!;
        target.Focus();
        editor.IsBusy = true;
        window.KeyPress(Key.Down, RawInputModifiers.Alt, PhysicalKey.ArrowDown, null);

        Assert.Equal(1, editor.CurrentSegmentNumber);
        editor.IsBusy = false;
        window.Close();
        editor.Dispose();
    }

    [AvaloniaFact]
    public void SpellOverlayRendersAndTheMenuTargetsTheWordUnderTheCaret()
    {
        var box = new SpellCheckTextBox
        {
            Text = "mundoo",
            SpellErrors = new[] { new SpellError("mundoo", 0, 6) },
            Width = 300,
            Height = 120
        };
        var overlay = new SpellUnderlineOverlay
        {
            Target = box,
            SpellErrors = box.SpellErrors,
            IsHitTestVisible = false
        };
        var grid = new Grid { Children = { box, overlay } };
        var window = new Window { Content = grid, Width = 400, Height = 200 };
        window.Show();
        window.UpdateLayout();

        var presenter = box.GetVisualDescendants().OfType<TextPresenter>().First();
        var rect = presenter.TextLayout!.HitTestTextPosition(2);
        var origin = presenter.TranslatePoint(default, box)!.Value;
        var local = new Point(origin.X + rect.X + (rect.Width / 2), origin.Y + (rect.Height / 2));
        var windowPoint = box.TranslatePoint(local, window)!.Value;
        box.Focus();

        window.MouseDown(windowPoint, MouseButton.Right);

        var error = box.ErrorAtCaret;
        Assert.NotNull(error);
        Assert.Equal("mundoo", error!.Word);

        window.MouseDown(new Point(250, 100), MouseButton.Right);
        Assert.Null(box.ErrorAtCaret);
        window.Close();
    }

    private static Project CreateProject(MainWindowViewModel shell)
    {
        var project = new Project { Name = "Obra" };
        shell.Projects.Create(project);
        var chapter = new Chapter { ProjectId = project.Id, Title = "Cap 1" };
        shell.Chapters.Create(chapter);
        shell.Segments.CreateMany(chapter.Id, new[]
        {
            new Segment { ChapterId = chapter.Id, Ordinal = 0, Source = "One." },
            new Segment { ChapterId = chapter.Id, Ordinal = 1, Source = "Two." }
        });
        return project;
    }
}
