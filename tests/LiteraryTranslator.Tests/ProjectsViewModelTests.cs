using LiteraryTranslator.Core.Models;
using LiteraryTranslator.ViewModels;
using Xunit;

namespace LiteraryTranslator.Tests;

public class ProjectsViewModelTests : IDisposable
{
    private readonly TestDatabase _test = new();
    private readonly MainWindowViewModel _shell;
    private readonly ProjectsViewModel _vm;

    public ProjectsViewModelTests()
    {
        _shell = new MainWindowViewModel(_test.Db);
        _vm = new ProjectsViewModel(_shell);
    }

    public void Dispose() => _test.Dispose();

    private Project CreateProject()
    {
        var project = new Project { Name = "Obra" };
        _shell.Projects.Create(project);
        _vm.Reload();
        return project;
    }

    [Fact]
    public void DeleteProject_RequiresConfirmation()
    {
        var project = CreateProject();

        _vm.RequestDelete(project);

        Assert.True(_vm.IsConfirmingDelete);
        Assert.NotNull(_shell.Projects.Get(project.Id));

        _vm.CancelDeleteCommand.Execute(null);

        Assert.False(_vm.IsConfirmingDelete);
        Assert.NotNull(_shell.Projects.Get(project.Id));
    }

    [Fact]
    public void ConfirmDelete_RemovesTheProjectAndItsData()
    {
        var project = CreateProject();
        var chapter = new Chapter { ProjectId = project.Id, Title = "Cap 1" };
        _shell.Chapters.Create(chapter);
        _shell.Segments.CreateMany(chapter.Id, new[]
        {
            new Segment { ChapterId = chapter.Id, Ordinal = 0, Source = "Hello." }
        });
        _shell.Glossary.Create(new GlossaryEntry { ProjectId = project.Id, Source = "moor", Target = "charneco" });

        _vm.RequestDelete(project);
        _vm.ConfirmDeleteCommand.Execute(null);

        Assert.Null(_shell.Projects.Get(project.Id));
        Assert.Empty(_vm.Projects);
        Assert.Empty(_shell.Chapters.GetByProject(project.Id));
        Assert.Empty(_shell.Glossary.GetByProject(project.Id));
        Assert.True(_vm.HasStatus);
    }

    [Fact]
    public void ProjectSettings_PersistDebounceSegmentationThresholdAndCurrency()
    {
        var project = CreateProject();
        var settings = _vm.CreateSettings(project);

        settings.DebounceMs = 1000;
        settings.SelectedSegmentationOption = settings.SegmentationOptions.First(option => option.Mode == SegmentationMode.Sentences);
        settings.SelectedTmThreshold = settings.TmThresholdOptions.First(option => Math.Abs(option.Value - 0.80) < 0.001);
        settings.SelectedGlossaryThreshold = settings.GlossaryThresholdOptions.First(option => Math.Abs(option.Value - 0.90) < 0.001);
        settings.CurrencySymbol = "R$";
        settings.SaveCurrencyCommand.Execute(null);

        var stored = _shell.Projects.Get(project.Id)!;
        Assert.Equal(1000, stored.AutoSaveDebounceMs);
        Assert.Equal(SegmentationMode.Sentences, stored.Segmentation);
        Assert.Equal(0.80, stored.TmThreshold, 3);
        Assert.Equal(0.90, stored.GlossaryThreshold, 3);
        Assert.Equal("R$", stored.CurrencySymbol);
    }
}
