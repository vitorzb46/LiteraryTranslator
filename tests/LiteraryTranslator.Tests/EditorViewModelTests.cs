using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using LiteraryTranslator.ViewModels;
using System.Globalization;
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

    private sealed class FakeTranslator : ITranslator
    {
        private readonly string _target;

        public FakeTranslator(string target) => _target = target;

        public int Calls { get; private set; }

        public Task<TranslationResult> TranslateAsync(string source, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(TranslationResult.Ok(_target));
        }
    }

    private sealed class BlockingTranslator : ITranslator
    {
        public TaskCompletionSource<TranslationResult> Gate { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<TranslationResult> TranslateAsync(string source, CancellationToken cancellationToken = default)
            => Gate.Task;
    }

    private sealed class FakeGrammarClient(string message) : IChatCompletionClient
    {
        public int Calls { get; private set; }

        public Task<ChatCompletionResult> CompleteAsync(
            string systemPrompt,
            string userPrompt,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new ChatCompletionResult(true, message, 1, 1, 0, null));
        }
    }

    private sealed class GatedGrammarClient : IChatCompletionClient
    {
        public TaskCompletionSource<ChatCompletionResult> Gate { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<ChatCompletionResult> CompleteAsync(
            string systemPrompt,
            string userPrompt,
            CancellationToken cancellationToken = default) => Gate.Task;
    }

    private EditorViewModel CreateEditor(
        Func<TranslationService>? factory = null,
        Func<GrammarService?>? grammarFactory = null,
        SpellCheckService? spellCheck = null)
    {
        var import = new ChapterImportService(_shell.Chapters, _shell.Segments);
        import.Import(_project.Id, "Cap 1", "Parágrafo A.\n\nParágrafo B.", SegmentationMode.Paragraphs);
        return new EditorViewModel(_shell, _project, factory, grammarFactory, spellCheck);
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
    public void EditingTheTranslationOfATranslatedSegment_ReturnsItToDraft()
    {
        using var editor = CreateEditor();
        editor.SelectedStatusOption = editor.StatusOptions.First(option => option.Value == SegmentStatus.Translated);
        Assert.Equal(SegmentStatus.Translated, editor.SelectedStatusOption!.Value);

        editor.TargetText = "Nova tradução";

        Assert.Equal(SegmentStatus.Draft, editor.SelectedStatusOption!.Value);
    }

    [Fact]
    public void StatusShortcuts_CycleAndWrapThroughTheOptions()
    {
        using var editor = CreateEditor();
        Assert.Equal(SegmentStatus.Empty, editor.SelectedStatusOption!.Value);

        editor.NextStatusCommand.Execute(null);
        Assert.Equal(SegmentStatus.Draft, editor.SelectedStatusOption!.Value);

        editor.PreviousStatusCommand.Execute(null);
        Assert.Equal(SegmentStatus.Empty, editor.SelectedStatusOption!.Value);

        editor.PreviousStatusCommand.Execute(null);
        Assert.Equal(SegmentStatus.Approved, editor.SelectedStatusOption!.Value);

        editor.NextStatusCommand.Execute(null);
        Assert.Equal(SegmentStatus.Empty, editor.SelectedStatusOption!.Value);
    }

    [Fact]
    public void Reopen_RestoresTheLastSegment()
    {
        using (var editor = CreateEditor())
        {
            editor.SelectedRow = editor.SegmentRows[1];
        }

        var stored = _shell.Projects.Get(_project.Id)!;
        using var reopened = new EditorViewModel(_shell, stored);

        Assert.Equal(2, reopened.CurrentSegmentNumber);
    }

    [Fact]
    public void Reopen_RestoresTheLastChapterAndSegment()
    {
        using (var editor = CreateEditor())
        {
            new ChapterImportService(_shell.Chapters, _shell.Segments)
                .Import(_project.Id, "Cap 2", "Frase X.\n\nFrase Y.", SegmentationMode.Paragraphs);
            editor.ReloadChapters();
            editor.SelectedChapter = editor.Chapters.First(chapter => chapter.Title == "Cap 2");
            editor.SelectedRow = editor.SegmentRows[1];
        }

        var stored = _shell.Projects.Get(_project.Id)!;
        using var reopened = new EditorViewModel(_shell, stored);

        Assert.Equal("Cap 2", reopened.SelectedChapter!.Title);
        Assert.Equal(2, reopened.CurrentSegmentNumber);
    }

    [Fact]
    public void ContextView_ListsTheNeighboursWithTheCurrentOne()
    {
        using var editor = CreateEditor();
        editor.ShowContextView = true;

        Assert.Equal(2, editor.ContextLines.Count);
        Assert.True(editor.ContextLines[0].IsCurrent);
        Assert.Equal("Parágrafo A.", editor.ContextLines[0].Text);

        editor.SelectedRow = editor.SegmentRows[1];

        Assert.False(editor.ContextLines[0].IsCurrent);
        Assert.True(editor.ContextLines[1].IsCurrent);
    }

    [Fact]
    public void WrapSelection_WrapsTheSelectedWord()
    {
        using var editor = CreateEditor();
        editor.TargetText = "Dois dias depois";

        var caret = editor.WrapSelection("u", 5, 4);

        Assert.Equal("Dois <u>dias</u> depois", editor.TargetText);
        Assert.Equal(12, caret);
    }

    [Fact]
    public void ViewButtons_ToggleBetweenSegmentAndContext()
    {
        using var editor = CreateEditor();

        editor.ShowContextModeCommand.Execute(null);
        Assert.True(editor.ShowContextView);
        Assert.False(editor.ShowOriginalView);

        editor.ShowSegmentModeCommand.Execute(null);
        Assert.False(editor.ShowContextView);
        Assert.True(editor.ShowOriginalView);
    }

    [Fact]
    public void ContextView_GroupsTheSentencesOfTheCurrentParagraph()
    {
        var chapter = new ChapterImportService(_shell.Chapters, _shell.Segments)
            .Import(
                _project.Id,
                "Cap S",
                "Primeira frase. Segunda frase.\n\nOutro parágrafo.",
                SegmentationMode.Sentences);
        using var editor = CreateEditor();
        editor.ReloadChapters();
        editor.SelectedChapter = editor.Chapters.First(item => item.Id == chapter.Id);
        editor.SelectedRow = editor.SegmentRows[1];
        editor.ShowContextView = true;

        Assert.Equal("Primeira frase. Segunda frase.", editor.ContextLines[0].Text);
        Assert.True(editor.ContextLines[0].IsCurrent);
        Assert.Equal("Outro parágrafo.", editor.ContextLines[1].Text);
        Assert.False(editor.ContextLines[1].IsCurrent);
    }

    [Fact]
    public void ContextView_CanShowTheTranslatedText()
    {
        using var editor = CreateEditor();
        editor.TargetText = "Um.";
        editor.SelectedRow = editor.SegmentRows[1];
        editor.TargetText = "Dois.";
        editor.SelectedRow = editor.SegmentRows[0];

        editor.ShowContextView = true;
        editor.ContextMode = "Traduzido";

        Assert.Equal(new[] { "Um.", "Dois." }, editor.ContextLines.Select(line => line.Text));
    }

    [Fact]
    public void GlossaryHits_AreNumberedAndCanBeInserted()
    {
        _shell.Glossary.Create(new GlossaryEntry
        {
            ProjectId = _project.Id,
            Source = "Parágrafo",
            Target = "Paragraph"
        });
        using var editor = CreateEditor();
        editor.ReloadGlossary();

        Assert.NotEmpty(editor.GlossaryHits);
        Assert.Equal("1.", editor.GlossaryHits[0].NumberLabel);
        Assert.Equal("Ctrl+1", editor.GlossaryHits[0].ShortcutLabel);

        var term = editor.GlossaryHits[0].Target;
        var caret = editor.InsertGlossaryTerm(0, 0, 0);

        Assert.NotNull(caret);
        Assert.Equal(term, editor.TargetText);
        Assert.Equal(term.Length, caret);
    }

    [Fact]
    public async Task Translate_SavesThePairToTheTm()
    {
        var fake = new FakeTranslator("Olá mundo.");
        using var editor = CreateEditor(() => new TranslationService(_shell.TranslationMemory, fake, null, () => false));

        await editor.TranslateCommand.ExecuteAsync(null);
        editor.FlushNow();

        var unit = Assert.Single(_shell.TranslationMemory.GetByProject(_project.Id));
        Assert.Equal("Parágrafo A.", unit.Source);
        Assert.Equal("Olá mundo.", unit.Target);
    }

    [Fact]
    public async Task EditingATranslatedSegment_UpdatesTheTmRow()
    {
        var fake = new FakeTranslator("Olá mundo.");
        using var editor = CreateEditor(() => new TranslationService(_shell.TranslationMemory, fake, null, () => false));
        await editor.TranslateCommand.ExecuteAsync(null);
        editor.FlushNow();

        editor.TargetText = "Olá, mundo!";
        editor.SelectedStatusOption = editor.StatusOptions.First(option => option.Value == SegmentStatus.Translated);
        editor.FlushNow();

        var unit = Assert.Single(_shell.TranslationMemory.GetByProject(_project.Id));
        Assert.Equal("Olá, mundo!", unit.Target);
        Assert.Equal(1, _shell.TranslationMemory.CountByProject(_project.Id));
    }

    [Fact]
    public void DraftEmptyAndSamePair_AreNotSaved()
    {
        using var editor = CreateEditor();

        editor.TargetText = "rascunho";
        editor.FlushNow();
        Assert.Equal(0, _shell.TranslationMemory.CountByProject(_project.Id));

        editor.TargetText = string.Empty;
        editor.SelectedStatusOption = editor.StatusOptions.First(option => option.Value == SegmentStatus.Translated);
        editor.FlushNow();
        Assert.Equal(0, _shell.TranslationMemory.CountByProject(_project.Id));

        editor.TargetText = "Parágrafo A.";
        editor.SelectedStatusOption = editor.StatusOptions.First(option => option.Value == SegmentStatus.Translated);
        editor.FlushNow();
        Assert.Empty(_shell.TranslationMemory.GetByProject(_project.Id));
    }

    [Fact]
    public async Task ReusedTm_WritesAndReadsThroughTheOwner()
    {
        var reused = new Project { Name = "Reuso", SourceLanguage = "en", TargetLanguage = "pt-BR" };
        new ProjectService(_shell.Projects, _shell.ProjectResources).Create(reused, null, _project.Id);
        new ChapterImportService(_shell.Chapters, _shell.Segments)
            .Import(reused.Id, "Cap", "Frase nova.", SegmentationMode.Paragraphs);

        var fake = new FakeTranslator("Frase nova traduzida.");
        using var editor = new EditorViewModel(
            _shell,
            reused,
            () => new TranslationService(_shell.TranslationMemory, fake, null, () => false));
        await editor.TranslateCommand.ExecuteAsync(null);
        editor.FlushNow();

        var unit = Assert.Single(_shell.TranslationMemory.GetByProject(_project.Id));
        Assert.Equal(_project.Id, unit.ProjectId);
        Assert.Equal(1, _shell.TranslationMemory.CountByProject(reused.Id));
        Assert.Single(_shell.TranslationMemory.Search(reused.Id, "Frase nova."));
    }

    [Fact]
    public void DeleteChapter_RequiresConfirmation()
    {
        using var editor = CreateEditor();
        editor.RequestDeleteChapterCommand.Execute(null);

        Assert.True(editor.IsConfirmingChapterDelete);
        Assert.Single(_shell.Chapters.GetByProject(_project.Id));

        editor.CancelDeleteChapterCommand.Execute(null);

        Assert.False(editor.IsConfirmingChapterDelete);
        Assert.Single(_shell.Chapters.GetByProject(_project.Id));
    }

    [Fact]
    public void ConfirmDeleteChapter_RemovesTheChapterAndItsSegments()
    {
        using var editor = CreateEditor();
        var chapter = _shell.Chapters.GetByProject(_project.Id).Single();

        editor.RequestDeleteChapterCommand.Execute(null);
        editor.ConfirmDeleteChapterCommand.Execute(null);

        Assert.Empty(_shell.Chapters.GetByProject(_project.Id));
        Assert.Empty(_shell.Segments.GetByChapter(chapter.Id));
        Assert.False(editor.HasChapter);
        Assert.False(editor.HasSegments);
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

        var group = Assert.Single(editor.ChapterQaGroups);
        Assert.Equal("Vazio/não traduzido", group.Title);
        Assert.Equal(2, group.Count);
        Assert.Equal("2 aviso(s) em 1 categoria(s)", editor.ChapterQaSummary);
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
            var unit = Assert.Single(_shell.TranslationMemory.GetByProject(_project.Id));
            Assert.Equal("Hello", unit.Source);
            Assert.Equal("Olá", unit.Target);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Translate_ExactFillsTheTargetAndMarksTranslated()
    {
        _shell.TranslationMemory.Create(new TmUnit
        {
            ProjectId = _project.Id,
            Source = "Parágrafo A.",
            Target = "Parágrafo A traduzido."
        });
        using var editor = CreateEditor();

        await editor.TranslateCommand.ExecuteAsync(null);

        Assert.Equal("Parágrafo A traduzido.", editor.TargetText);
        Assert.Equal(SegmentStatus.Translated, editor.SelectedStatusOption!.Value);
        Assert.False(editor.HasSuggestion);
    }

    [Fact]
    public async Task Translate_SuggestionShowsTheThreeActions()
    {
        _shell.TranslationMemory.Create(new TmUnit
        {
            ProjectId = _project.Id,
            Source = "Parágrafo B.",
            Target = "Sugestão."
        });
        using var editor = CreateEditor();

        await editor.TranslateCommand.ExecuteAsync(null);

        Assert.True(editor.HasSuggestion);
        Assert.Equal("Sugestão.", editor.PendingSuggestion);
        Assert.Equal(string.Empty, editor.TargetText);
        Assert.True(editor.ReutilizarSugestaoCommand.CanExecute(null));
        Assert.True(editor.EditarSugestaoCommand.CanExecute(null));
        Assert.True(editor.NovaTraducaoCommand.CanExecute(null));
    }

    [Fact]
    public async Task Reutilizar_AppliesTheSuggestionAsTranslated()
    {
        _shell.TranslationMemory.Create(new TmUnit
        {
            ProjectId = _project.Id,
            Source = "Parágrafo B.",
            Target = "Sugestão."
        });
        using var editor = CreateEditor();
        await editor.TranslateCommand.ExecuteAsync(null);

        editor.ReutilizarSugestaoCommand.Execute(null);

        Assert.Equal("Sugestão.", editor.TargetText);
        Assert.Equal(SegmentStatus.Translated, editor.SelectedStatusOption!.Value);
        Assert.False(editor.HasSuggestion);
    }

    [Fact]
    public async Task NovaTraducao_SkipsTheTmAndCallsTheMachine()
    {
        _shell.TranslationMemory.Create(new TmUnit
        {
            ProjectId = _project.Id,
            Source = "Parágrafo A",
            Target = "Sugestão."
        });
        var fake = new FakeTranslator("Máquina.");
        using var editor = CreateEditor(() => new TranslationService(_shell.TranslationMemory, fake, null, () => false));

        await editor.NovaTraducaoCommand.ExecuteAsync(null);

        Assert.Equal("Máquina.", editor.TargetText);
        Assert.Equal(1, fake.Calls);
    }

    [Fact]
    public async Task Translate_WhileBusy_KeepsTheSegmentAndAppliesToIt()
    {
        var gate = new BlockingTranslator();
        using var editor = CreateEditor(() => new TranslationService(_shell.TranslationMemory, gate, null, () => false));

        var translation = editor.TranslateCommand.ExecuteAsync(null);
        await editor.NextSegmentCommand.ExecuteAsync(null);

        Assert.Equal(1, editor.CurrentSegmentNumber);
        Assert.True(editor.IsBusy);

        gate.Gate.SetResult(TranslationResult.Ok("Traduzido."));
        await translation;
        editor.FlushNow();

        Assert.Equal("Traduzido.", editor.TargetText);
        Assert.False(editor.IsBusy);
        var chapterId = _shell.Chapters.GetByProject(_project.Id)[0].Id;
        var stored = _shell.Segments.GetByChapter(chapterId);
        Assert.Equal("Traduzido.", stored[0].Target);
        Assert.Equal(string.Empty, stored[1].Target);
    }

    [Fact]
    public async Task Translate_WhileBusy_BlocksChapterSwitch()
    {
        var import = new ChapterImportService(_shell.Chapters, _shell.Segments);
        import.Import(_project.Id, "Cap 1", "Parágrafo A.\n\nParágrafo B.", SegmentationMode.Paragraphs);
        import.Import(_project.Id, "Cap 2", "Outro parágrafo.", SegmentationMode.Paragraphs);

        var gate = new BlockingTranslator();
        using var editor = new EditorViewModel(
            _shell,
            _project,
            () => new TranslationService(_shell.TranslationMemory, gate, null, () => false));
        var cap1 = editor.Chapters.Single(chapter => chapter.Title == "Cap 1");
        var cap2 = editor.Chapters.Single(chapter => chapter.Title == "Cap 2");

        var translation = editor.TranslateCommand.ExecuteAsync(null);
        editor.SelectedChapter = cap2;

        Assert.Equal(cap1.Id, editor.SelectedChapter!.Id);

        gate.Gate.SetResult(TranslationResult.Ok("Traduzido."));
        await translation;
        editor.FlushNow();

        Assert.Equal("Traduzido.", _shell.Segments.GetByChapter(cap1.Id)[0].Target);
        Assert.Equal(string.Empty, _shell.Segments.GetByChapter(cap2.Id)[0].Target);
    }

    [Fact]
    public async Task Editar_AppliesTheSuggestionAsDraft()
    {
        _shell.TranslationMemory.Create(new TmUnit
        {
            ProjectId = _project.Id,
            Source = "Parágrafo B.",
            Target = "Sugestão."
        });
        using var editor = CreateEditor();
        await editor.TranslateCommand.ExecuteAsync(null);

        editor.EditarSugestaoCommand.Execute(null);

        Assert.Equal("Sugestão.", editor.TargetText);
        Assert.Equal(SegmentStatus.Draft, editor.SelectedStatusOption!.Value);
        Assert.False(editor.HasSuggestion);
    }

    [Fact]
    public void UsageText_ShowsSessionAndProject()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
        try
        {
            _shell.UsageService.Record(_project, new LlmProvider { Name = "P", Model = "m" }, 100, 50, 40);
            using var editor = CreateEditor();

            Assert.Equal(
                "sessão 1 chamada · US$ 0,0000 · cache 40% | projeto 1 chamada · US$ 0,0000 · cache 40%",
                editor.UsageText);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [Fact]
    public async Task Translate_OfflineShowsTheOfflineMessage()
    {
        _shell.Settings.Set("offline", "true");
        using var editor = CreateEditor();

        await editor.TranslateCommand.ExecuteAsync(null);

        Assert.True(editor.HasError);
        Assert.Equal("Tradução não disponível offline.", editor.ErrorMessage);
        Assert.Equal(string.Empty, editor.TargetText);
    }

    [Fact]
    public void SaveContext_IsPersisted()
    {
        using var editor = CreateEditor();

        editor.FixedContext = "Nova nota.";
        editor.SaveContextCommand.Execute(null);

        Assert.Equal("Nova nota.", _shell.Projects.Get(_project.Id)!.FixedContext);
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

    [Fact]
    public void AddNote_ListsItAndShowsTheSegmentIndicator()
    {
        using var editor = CreateEditor();

        editor.NewNoteText = "Revisar o tom.";
        editor.AddNoteCommand.Execute(null);

        Assert.Single(editor.SegmentNotes);
        Assert.True(editor.HasNotes);
        Assert.Equal("Revisar o tom.", editor.SegmentNotes[0].Text);
        Assert.False(string.IsNullOrWhiteSpace(editor.SegmentNotes[0].Author));
        Assert.True(editor.SegmentRows[0].HasNotes);
        Assert.Equal(1, editor.SegmentRows[0].NoteCount);
        Assert.Equal(1, _shell.SegmentNotes.CountBySegment(editor.SegmentRows[0].Id));
    }

    [Fact]
    public void Notes_CanBeResolvedAndDeleted()
    {
        using var editor = CreateEditor();
        editor.NewNoteText = "Nota";
        editor.AddNoteCommand.Execute(null);

        editor.SegmentNotes[0].ResolveCommand.Execute(null);
        Assert.True(editor.SegmentNotes[0].Resolved);
        Assert.True(_shell.SegmentNotes.GetBySegment(editor.SegmentRows[0].Id)[0].Resolved);

        editor.SegmentNotes[0].DeleteCommand.Execute(null);
        Assert.Empty(editor.SegmentNotes);
        Assert.False(editor.HasNotes);
        Assert.Equal(0, editor.SegmentRows[0].NoteCount);
    }

    [Fact]
    public void Statistics_AreRefreshedFromTheChapter()
    {
        using var editor = CreateEditor();

        editor.TargetText = "Olá <b>mundo</b>";
        editor.SelectedStatusOption = editor.StatusOptions.First(option => option.Value == SegmentStatus.Translated);

        Assert.Equal(2, editor.StatsSegments);
        Assert.Equal(2, editor.StatsTargetWords);
        Assert.Equal(9, editor.StatsTargetCharacters);
        Assert.Equal(50, editor.StatsPercentTranslated);
    }

    [Fact]
    public void ExportBilingual_WritesTheSelectedFormatAndLayout()
    {
        using var editor = CreateEditor();
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".html");

        try
        {
            editor.SelectedBilingualFormat = "HTML";
            editor.SelectedBilingualLayout = "Intercalado";

            var result = editor.ExportBilingual(path);

            Assert.True(result.Success);
            Assert.True(File.Exists(path));
            var html = File.ReadAllText(path);
            Assert.StartsWith("<!DOCTYPE html>", html);
            Assert.DoesNotContain("<table", html);
            Assert.Contains("Original:", html);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void SearchTm_ListsEntriesFromSourceOrTargetAndAppliesTheTarget()
    {
        _shell.TranslationMemory.Create(new TmUnit
        {
            ProjectId = _project.Id,
            Source = "moor",
            Target = "charneco"
        });
        using var editor = CreateEditor();

        editor.TmSearchText = "charneco";
        editor.SearchTmCommand.Execute(null);

        Assert.True(editor.HasTmSearchResults);
        Assert.Single(editor.TmSearchResults);
        Assert.Contains("1 entrada", editor.TmSearchSummary);

        editor.TmSearchResults[0].UseCommand.Execute(null);
        Assert.Equal("charneco", editor.TargetText);
    }

    [Fact]
    public void SpellErrors_AreComputedForTheTarget()
    {
        var directory = Path.Combine(Path.GetTempPath(), "lt-spell-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "pt-BR.aff"), "SET UTF-8\n");
        File.WriteAllText(Path.Combine(directory, "pt-BR.dic"), "1\ncasa\n");

        try
        {
            using var editor = CreateEditor(spellCheck: new SpellCheckService(directory));
            editor.TargetText = "casa mundoo";
            editor.RefreshSpellingNow();

            var error = Assert.Single(editor.SpellErrors);
            Assert.Equal("mundoo", error.Word);
            Assert.False(editor.IsSpellDictionaryMissing);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void MissingSpellDictionary_ShowsTheMessage()
    {
        var directory = Path.Combine(Path.GetTempPath(), "lt-spell-missing-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        try
        {
            using var editor = CreateEditor(spellCheck: new SpellCheckService(directory));
            editor.TargetText = "casa";
            editor.RefreshSpellingNow();

            Assert.True(editor.IsSpellDictionaryMissing);
            Assert.Contains("não instalado", editor.SpellDictionaryMessage);
            Assert.Empty(editor.SpellErrors);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void TmSearch_ShowsNoResultsAndRefreshesAfterImport()
    {
        using var editor = CreateEditor();
        editor.TmSearchText = "Hello";
        editor.SearchTmCommand.Execute(null);

        Assert.True(editor.HasTmSearch);
        Assert.True(editor.HasTmSearchNoResults);
        Assert.Equal("Nenhuma entrada.", editor.TmSearchSummary);

        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".tmx");
        File.WriteAllText(path, """
            <?xml version="1.0" encoding="UTF-8"?>
            <tmx version="1.4"><body><tu>
              <tuv xml:lang="en"><seg>Hello</seg></tuv>
              <tuv xml:lang="pt-BR"><seg>Olá</seg></tuv>
            </tu></body></tmx>
            """);

        try
        {
            Assert.True(editor.ImportResources(path).Success);
            Assert.True(editor.HasTmSearchResults);
            Assert.False(editor.HasTmSearchNoResults);
            Assert.Equal("1 entrada.", editor.TmSearchSummary);
            Assert.Equal("Hello", editor.TmSearchResults[0].SourceContext);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void SearchResults_AreClearedWhenTheTargetChanges()
    {
        using var editor = CreateEditor();
        editor.SearchText = "Parágrafo";
        editor.SearchCommand.Execute(null);
        Assert.True(editor.HasSearched);

        editor.TargetText = "outro texto";

        Assert.False(editor.HasSearched);
        Assert.Empty(editor.SearchResults);
    }

    [Fact]
    public void NoteDraft_IsClearedWhenTheSegmentChanges()
    {
        using var editor = CreateEditor();
        editor.NewNoteText = "rascunho";

        editor.SelectedRow = editor.SegmentRows[1];

        Assert.Equal(string.Empty, editor.NewNoteText);
    }

    [Fact]
    public async Task GrammarResult_FromAnotherSegment_IsDiscarded()
    {
        var client = new GatedGrammarClient();
        using var editor = CreateEditor(grammarFactory: () => new GrammarService(client));
        editor.TargetText = "Ele vaiu.";

        var pending = editor.CheckGrammarCommand.ExecuteAsync(null);
        editor.SelectedRow = editor.SegmentRows[1];
        client.Gate.SetResult(new ChatCompletionResult(true, "Ajuste", 1, 1, 0, null));
        await pending;

        Assert.False(editor.HasGrammarResult);
    }

    [Fact]
    public void RunChapterQa_WithNoSegments_ShowsTheMessage()
    {
        using var editor = new EditorViewModel(_shell, _project);

        editor.RunChapterQaCommand.Execute(null);

        Assert.Equal("Nenhum segmento para verificar", editor.ChapterQaSummary);
    }

    [Fact]
    public async Task CheckGrammar_WithoutLlm_ShowsUnavailable()
    {
        using var editor = CreateEditor();
        editor.TargetText = "Ele vaiu.";

        await editor.CheckGrammarCommand.ExecuteAsync(null);

        Assert.Equal("Verificação gramatical indisponível", editor.GrammarMessage);
        Assert.True(editor.HasGrammarResult);
    }

    [Fact]
    public async Task CheckGrammar_WithLlm_ShowsTheSuggestions()
    {
        var client = new FakeGrammarClient("Ajuste: \"Ele foi\".");
        using var editor = CreateEditor(grammarFactory: () => new GrammarService(client));
        editor.TargetText = "Ele vaiu.";

        await editor.CheckGrammarCommand.ExecuteAsync(null);

        Assert.Equal("Ajuste: \"Ele foi\".", editor.GrammarMessage);
        Assert.Equal(1, client.Calls);
    }

    [Fact]
    public async Task CheckGrammar_WithNoTarget_ShowsNothingToCheck()
    {
        var client = new FakeGrammarClient("x");
        using var editor = CreateEditor(grammarFactory: () => new GrammarService(client));

        await editor.CheckGrammarCommand.ExecuteAsync(null);

        Assert.Equal("Nada para verificar.", editor.GrammarMessage);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task SearchAndReplace_AreBlockedWhileTranslating()
    {
        var gate = new BlockingTranslator();
        using var editor = CreateEditor(() => new TranslationService(
            _shell.TranslationMemory, gate, null, () => false));
        var translation = editor.TranslateCommand.ExecuteAsync(null);
        Assert.True(editor.IsBusy);

        editor.SearchText = "Parágrafo";
        editor.SearchCommand.Execute(null);
        var second = editor.SearchResults.Single(result => result.Hit.Ordinal == 1);
        editor.ActivateSearchHit(second);
        Assert.Equal(1, editor.CurrentSegmentNumber);

        editor.ReplaceFind = "Parágrafo";
        editor.ReplaceWith = "Bloco";
        editor.SelectedReplaceScope = "Original";
        editor.ReplaceNextCommand.Execute(null);
        Assert.Equal(1, editor.CurrentSegmentNumber);
        Assert.False(editor.IsReplacePending);

        gate.Gate.SetResult(TranslationResult.Ok("Traduzido."));
        await translation;
        editor.FlushNow();
    }

    [Fact]
    public void ReplaceAll_PersistsAfterAFlush()
    {
        using var editor = CreateEditor();
        editor.TargetText = "Maria mar";

        editor.ReplaceFind = "mar";
        editor.ReplaceWith = "x";
        editor.SelectedReplaceScope = "Traduzido";
        editor.ReplaceAllCommand.Execute(null);
        editor.FlushNow();

        Assert.Equal("xia x", _shell.Segments.Get(editor.SegmentRows[0].Id)!.Target);
    }

    [Fact]
    public void ReplaceNext_RejectsAConfirmedMatchAfterTheTextChanges()
    {
        using var editor = CreateEditor();
        editor.TargetText = "Maria";
        editor.FlushNow();
        editor.ReplaceFind = "mar";
        editor.ReplaceWith = "x";
        editor.SelectedReplaceScope = "Traduzido";
        editor.ReplaceNextCommand.Execute(null);
        Assert.True(editor.IsReplacePending);

        editor.TargetText = "ABMaria";
        editor.ConfirmReplaceCommand.Execute(null);

        Assert.False(editor.IsReplacePending);
        Assert.Equal("ABMaria", editor.TargetText);
        Assert.Contains("mudou", editor.ReplaceSummary);
    }

    [Fact]
    public void ReplaceAll_InTheSource_RefreshesTheGlossaryPanel()
    {
        _shell.Glossary.Create(new GlossaryEntry
        {
            ProjectId = _project.Id,
            Source = "Parágrafo",
            Target = "Paragraph"
        });
        using var editor = CreateEditor();
        editor.ReloadGlossary();
        Assert.True(editor.HasGlossaryHits);

        editor.SelectedReplaceScope = "Original";
        editor.ReplaceFind = "Parágrafo";
        editor.ReplaceWith = "Bloco";
        editor.ReplaceAllCommand.Execute(null);

        Assert.False(editor.HasGlossaryHits);
    }

    [Fact]
    public void ReplaceAll_InTheSource_RefreshesTheStatistics()
    {
        using var editor = CreateEditor();

        editor.ReplaceFind = "Parágrafo";
        editor.ReplaceWith = "Bloco novo";
        editor.SelectedReplaceScope = "Original";
        editor.ReplaceAllCommand.Execute(null);

        Assert.Equal(6, editor.StatsSourceWords);
    }

    [Fact]
    public void ExportBilingual_WithNoSegments_Fails()
    {
        using var editor = new EditorViewModel(_shell, _project);
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".html");

        var result = editor.ExportBilingual(path);

        Assert.False(result.Success);
        Assert.Contains("Nenhum segmento", editor.BilingualExportMessage);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void ExportBilingual_WritesDocxInTheInterleavedMode()
    {
        using var editor = CreateEditor();
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".docx");

        try
        {
            editor.SelectedBilingualFormat = "DOCX";
            editor.SelectedBilingualLayout = "Intercalado";

            Assert.True(editor.ExportBilingual(path).Success);

            using var document = WordprocessingDocument.Open(path, false);
            var paragraphs = document.MainDocumentPart!.Document!.Body!.Elements<Paragraph>()
                .Select(paragraph => paragraph.InnerText)
                .ToList();
            Assert.Equal(
                new[]
                {
                    "Original: Parágrafo A.",
                    "Tradução: Parágrafo A.",
                    "Original: Parágrafo B.",
                    "Tradução: Parágrafo B."
                },
                paragraphs);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ReplaceAll_FindsOnlyTheSelectedScopeAndCounts()
    {
        using var editor = CreateEditor();
        editor.TargetText = "Maria mar";
        editor.FlushNow();

        editor.ReplaceFind = "mar";
        editor.ReplaceWith = "x";
        editor.SelectedReplaceScope = "Traduzido";
        editor.ReplaceAllCommand.Execute(null);

        Assert.Equal("xia x", editor.TargetText);
        Assert.Contains("2 substituições", editor.ReplaceSummary);
        Assert.Equal("Parágrafo A.", editor.SourceText);
    }

    [Fact]
    public void ReplaceAll_OriginalScope_ChangesTheSource()
    {
        using var editor = CreateEditor();

        editor.ReplaceFind = "Parágrafo";
        editor.ReplaceWith = "Bloco";
        editor.SelectedReplaceScope = "Original";
        editor.ReplaceAllCommand.Execute(null);

        Assert.Equal("Bloco A.", editor.SourceText);
        Assert.Contains("2 substituições", editor.ReplaceSummary);
        Assert.Equal(string.Empty, editor.TargetText);
    }

    [Fact]
    public void ReplaceAll_WithEmptyFind_ReportsItAndKeepsTheText()
    {
        using var editor = CreateEditor();
        editor.TargetText = "Maria";
        editor.FlushNow();

        editor.ReplaceFind = "   ";
        editor.ReplaceAllCommand.Execute(null);

        Assert.Equal("Maria", editor.TargetText);
        Assert.Equal("Informe o texto a localizar.", editor.ReplaceSummary);
    }

    [Fact]
    public void ReplaceNext_OnlyReplacesAfterConfirmation()
    {
        using var editor = CreateEditor();
        editor.TargetText = "Maria mar";
        editor.FlushNow();
        editor.ReplaceFind = "mar";
        editor.ReplaceWith = "x";
        editor.SelectedReplaceScope = "Traduzido";

        editor.ReplaceNextCommand.Execute(null);
        Assert.True(editor.IsReplacePending);
        Assert.Equal("Maria mar", editor.TargetText);
        Assert.Contains("segmento 1", editor.PendingReplaceLabel);

        editor.ConfirmReplaceCommand.Execute(null);
        Assert.False(editor.IsReplacePending);
        Assert.Equal("xia mar", editor.TargetText);
        Assert.Contains("1 substituição", editor.ReplaceSummary);
    }

    [Fact]
    public void ReplaceNext_CanBeCancelled()
    {
        using var editor = CreateEditor();
        editor.TargetText = "Maria";
        editor.FlushNow();
        editor.ReplaceFind = "mar";
        editor.ReplaceWith = "x";
        editor.SelectedReplaceScope = "Traduzido";
        editor.ReplaceNextCommand.Execute(null);

        editor.CancelReplaceCommand.Execute(null);

        Assert.False(editor.IsReplacePending);
        Assert.Equal("Maria", editor.TargetText);
    }

    [Fact]
    public void Search_ListsHitsAndActivatesTheSegment()
    {
        using var editor = CreateEditor();

        editor.SearchText = "Parágrafo";
        editor.SearchCommand.Execute(null);

        Assert.True(editor.HasSearchResults);
        Assert.Equal(2, editor.SearchResults.Count);
        Assert.Contains("2 ocorrências", editor.SearchSummary);

        SearchHit? activated = null;
        editor.SearchHitActivated += hit => activated = hit;
        var second = editor.SearchResults.Single(result => result.Hit.Ordinal == 1);
        editor.ActivateSearchHit(second);

        Assert.Equal(2, editor.CurrentSegmentNumber);
        Assert.NotNull(activated);
        Assert.Equal(second.Hit.MatchIndex, activated!.MatchIndex);
        Assert.Equal("original", activated.Field);
    }

    [Fact]
    public void Search_WithNoMatches_ReportsIt()
    {
        using var editor = CreateEditor();

        editor.SearchText = "inexistente";
        editor.SearchCommand.Execute(null);

        Assert.False(editor.HasSearchResults);
        Assert.True(editor.HasSearched);
        Assert.Contains("Nenhuma", editor.SearchSummary);
    }

    [Fact]
    public void Notes_FollowTheCurrentSegment()
    {
        using var editor = CreateEditor();
        editor.NewNoteText = "Nota do primeiro.";
        editor.AddNoteCommand.Execute(null);

        editor.SelectedRow = editor.SegmentRows[1];
        Assert.False(editor.HasNotes);

        editor.SelectedRow = editor.SegmentRows[0];
        Assert.True(editor.HasNotes);
        Assert.Single(editor.SegmentNotes);
    }
}
