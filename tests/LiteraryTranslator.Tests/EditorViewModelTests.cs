using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using LiteraryTranslator.ViewModels;
using Xunit;

namespace LiteraryTranslator.Tests;

/// <summary>
/// F6: view-model-level tests for the editor (navigation flush, status transition, chapter QA and
/// settings persistence). They run without starting the Avalonia platform.
/// </summary>
public class EditorViewModelTests : IDisposable
{
    private readonly TestDatabase _test = new();
    private readonly MainWindowViewModel _shell;
    private readonly Project _project;

    public EditorViewModelTests()
    {
        _shell = new MainWindowViewModel(_test.Db);
        _project = new Project { Name = "Obra", SourceLanguage = "en", TargetLanguage = "pt-BR" };
        new ProjectService(_shell.Projects, _shell.ProjectResources).Create(_project, null, null);
    }

    public void Dispose() => _test.Dispose();

    private EditorViewModel CreateEditor()
    {
        var import = new ChapterImportService(_shell.Chapters, _shell.Segments);
        import.Import(_project.Id, "Cap 1", "Parágrafo A.\n\nParágrafo B.", SegmentationMode.Paragraphs);
        return new EditorViewModel(_shell, _project);
    }

    [Fact]
    public void Editor_LoadsSegmentsAndProgress()
    {
        using var editor = CreateEditor();

        Assert.Equal(2, editor.SegmentRows.Count);
        Assert.True(editor.HasSegments);
        Assert.Equal(1, editor.CurrentSegmentNumber);
    }

    [Fact]
    public async Task Navigation_FlushesTheCurrentSegment()
    {
        using var editor = CreateEditor();
        editor.TargetText = "Tradução A";

        await editor.NextSegmentCommand.ExecuteAsync(null);

        Assert.Equal(2, editor.CurrentSegmentNumber);
        var chapter = _shell.Chapters.GetByProject(_project.Id)[0];
        var stored = _shell.Segments.GetByChapter(chapter.Id);
        Assert.Equal("Tradução A", stored[0].Target);
    }

    [Fact]
    public void Typing_FromEmptyBecomesDraft()
    {
        using var editor = CreateEditor();

        editor.TargetText = "Tradução";

        Assert.NotNull(editor.SelectedStatusOption);
        Assert.Equal(SegmentStatus.Draft, editor.SelectedStatusOption!.Value);
    }

    [Fact]
    public void RunChapterQa_GroupsIssuesByCategory()
    {
        using var editor = CreateEditor();

        editor.RunChapterQaCommand.Execute(null);

        Assert.True(editor.HasChapterQa);
        Assert.Contains(editor.ChapterQaGroups, group => group.Title.Length > 0);
    }

    [Fact]
    public void ImportResources_AddsTheTmxUnits()
    {
        using var editor = CreateEditor();
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".tmx");
        File.WriteAllText(path, """
            <?xml version="1.0" encoding="UTF-8"?>
            <tmx version="1.4">
              <header creationtool="t" creationtoolversion="1" datatype="plaintext" segtype="sentence" adminlang="en" srclang="en" o-tmf="x"/>
              <body>
                <tu><tuv xml:lang="en"><seg>Hello</seg></tuv><tuv xml:lang="pt-BR"><seg>Olá</seg></tuv></tu>
              </body>
            </tmx>
            """);

        try
        {
            var result = editor.ImportResources(path);

            Assert.True(result.Success);
            Assert.Equal(1, _shell.TranslationMemory.CountByProject(_project.Id));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void GlossaryThresholdChange_IsPersisted()
    {
        using var editor = CreateEditor();

        editor.SelectedGlossaryThresholdOption = editor.GlossaryThresholdOptions
            .First(option => Math.Abs(option.Value - 0.80) < 0.001);

        Assert.Equal(0.80, _shell.Projects.Get(_project.Id)!.GlossaryThreshold, 3);
    }

    [Fact]
    public void SegmentationChange_IsPersisted()
    {
        using var editor = CreateEditor();

        editor.SelectedSegmentationOption = editor.SegmentationOptions
            .First(option => option.Mode == SegmentationMode.Sentences);

        Assert.Equal(SegmentationMode.Sentences, _shell.Projects.Get(_project.Id)!.Segmentation);
    }

    [Fact]
    public void DebounceChange_IsPersisted()
    {
        using var editor = CreateEditor();

        editor.DebounceMs = 900;

        Assert.Equal(900, _shell.Projects.Get(_project.Id)!.AutoSaveDebounceMs);
    }
}
