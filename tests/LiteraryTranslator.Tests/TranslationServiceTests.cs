using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class TranslationServiceTests : IDisposable
{
    private sealed class FakeTranslator : ITranslator
    {
        public int Calls { get; private set; }

        public TranslationResult Result { get; set; } = TranslationResult.Ok("traduzido");

        public Task<TranslationResult> TranslateAsync(string source, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(Result);
        }
    }

    private readonly TestDatabase _test = new();
    private readonly TmRepository _tm;
    private readonly FakeTranslator _translator = new();
    private readonly Project _project;

    public TranslationServiceTests()
    {
        var projects = new ProjectRepository(_test.Db);
        _project = new Project { Name = "A" };
        projects.Create(_project);
        _tm = new TmRepository(_test.Db);
    }

    public void Dispose() => _test.Dispose();

    private TranslationService Service(bool offline = false, ITranslator? translator = null)
        => new(_tm, translator ?? _translator, () => offline);

    [Fact]
    public async Task Exact_ReusesWithoutCallingTheTranslator()
    {
        _tm.Create(new TmUnit { ProjectId = _project.Id, Source = "Hello world.", Target = "Olá mundo." });

        var outcome = await Service().TranslateAsync(_project.Id, "Hello world.", 0.70);

        Assert.Equal(TranslationOutcomeKind.Exact, outcome.Kind);
        Assert.Equal("Olá mundo.", outcome.Target);
        Assert.Equal(0, _translator.Calls);
    }

    [Fact]
    public async Task EmptyMachineTarget_ReturnsError()
    {
        _translator.Result = TranslationResult.Ok("");

        var outcome = await Service().TranslateAsync(_project.Id, "A new source.", 0.70);

        Assert.Equal(TranslationOutcomeKind.Error, outcome.Kind);
        Assert.Equal("O tradutor retornou uma tradução vazia.", outcome.Message);
    }

    [Fact]
    public async Task EmptyTmTarget_ReturnsError()
    {
        _tm.Create(new TmUnit { ProjectId = _project.Id, Source = "Hello world.", Target = "" });

        var outcome = await Service().TranslateAsync(_project.Id, "Hello world.", 0.70);

        Assert.Equal(TranslationOutcomeKind.Error, outcome.Kind);
        Assert.Equal("A memória retornou uma tradução vazia.", outcome.Message);
        Assert.Equal(0, _translator.Calls);
    }

    [Fact]
    public async Task Suggestion_AboveThresholdDoesNotCallTheTranslator()
    {
        _tm.Create(new TmUnit { ProjectId = _project.Id, Source = "The Wang family owned shops.", Target = "A família Wang possuía lojas." });

        var outcome = await Service().TranslateAsync(_project.Id, "The Wang family owned shops and land.", 0.70);

        Assert.Equal(TranslationOutcomeKind.Suggestion, outcome.Kind);
        Assert.True(outcome.Score >= 0.70);
        Assert.Equal(0, _translator.Calls);
    }

    [Fact]
    public async Task BelowThreshold_CallsTheTranslator()
    {
        _tm.Create(new TmUnit { ProjectId = _project.Id, Source = "The Wang family owned shops.", Target = "A família Wang possuía lojas." });

        var outcome = await Service().TranslateAsync(_project.Id, "Completely unrelated weather report.", 0.70);

        Assert.Equal(TranslationOutcomeKind.Translated, outcome.Kind);
        Assert.Equal("traduzido", outcome.Target);
        Assert.Equal(1, _translator.Calls);
    }

    [Fact]
    public async Task Offline_DoesNotCallTheTranslator()
    {
        var outcome = await Service(offline: true).TranslateAsync(_project.Id, "Hello.", 0.70);

        Assert.Equal(TranslationOutcomeKind.Offline, outcome.Kind);
        Assert.Equal(0, _translator.Calls);
    }

    [Fact]
    public async Task NoLlm_FallsBackToMyMemory()
    {
        var myMemory = new FakeTranslator { Result = TranslationResult.Ok("via mymemory") };
        var service = new TranslationService(_tm, null, myMemory, () => false);

        var outcome = await service.TranslateAsync(_project.Id, "Hello.", 0.70);

        Assert.Equal(TranslationOutcomeKind.Translated, outcome.Kind);
        Assert.Equal("via mymemory", outcome.Target);
        Assert.Equal(1, myMemory.Calls);
    }

    [Fact]
    public async Task TranslatorEmptyTarget_ReturnsError()
    {
        _translator.Result = TranslationResult.Ok("   ");

        var outcome = await Service().TranslateAsync(_project.Id, "Hello.", 0.70);

        Assert.Equal(TranslationOutcomeKind.Error, outcome.Kind);
        Assert.Null(outcome.Target);
    }

    [Fact]
    public async Task NoProvider_ReturnsError()
    {
        var outcome = await new TranslationService(_tm, null, () => false)
            .TranslateAsync(_project.Id, "Hello.", 0.70);

        Assert.Equal(TranslationOutcomeKind.Error, outcome.Kind);
        Assert.Equal("Nenhum provedor de tradução configurado.", outcome.Message);
        Assert.Null(outcome.Target);
    }

    [Fact]
    public async Task TranslatorFailure_ReturnsErrorWithoutTarget()
    {
        _translator.Result = TranslationResult.Fail("HTTP 500");

        var outcome = await Service().TranslateAsync(_project.Id, "Hello.", 0.70);

        Assert.Equal(TranslationOutcomeKind.Error, outcome.Kind);
        Assert.Null(outcome.Target);
        Assert.Contains("HTTP 500", outcome.Message);
    }
}
