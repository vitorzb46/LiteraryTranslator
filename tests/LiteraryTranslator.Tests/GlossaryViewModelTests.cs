using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.ViewModels;
using Xunit;

namespace LiteraryTranslator.Tests;

public class GlossaryViewModelTests : IDisposable
{
    private readonly TestDatabase _test = new();
    private readonly Project _project;
    private readonly GlossaryRepository _glossary;
    private readonly GlossaryViewModel _vm;

    public GlossaryViewModelTests()
    {
        var projects = new ProjectRepository(_test.Db);
        _project = new Project { Name = "A" };
        projects.Create(_project);
        _glossary = new GlossaryRepository(_test.Db);
        _vm = new GlossaryViewModel(_glossary, _project.Id);
    }

    public void Dispose() => _test.Dispose();

    [Fact]
    public void NewAndSave_AddsTheTerm()
    {
        _vm.NewCommand.Execute(null);
        _vm.Source = "moor";
        _vm.Target = "charneco";
        _vm.Note = "nota";
        _vm.SaveCommand.Execute(null);

        Assert.Single(_vm.Entries);
        var stored = _glossary.GetByProject(_project.Id).Single();
        Assert.Equal("moor", stored.Source);
        Assert.Equal("charneco", stored.Target);
        Assert.Equal("nota", stored.Note);
        Assert.False(_vm.IsEditing);
    }

    [Fact]
    public void StartNew_PrefillsOnlyTheGivenSide()
    {
        _vm.StartNew("moor", null);
        Assert.Equal("moor", _vm.Source);
        Assert.Equal(string.Empty, _vm.Target);
        Assert.True(_vm.IsEditing);

        _vm.NewCommand.Execute(null);
        Assert.Equal(string.Empty, _vm.Source);
        Assert.Equal(string.Empty, _vm.Target);

        _vm.StartNew(null, "charneco");
        Assert.Equal(string.Empty, _vm.Source);
        Assert.Equal("charneco", _vm.Target);
    }

    [Fact]
    public void DeleteRequest_ThenNew_DoesNotDeleteTheOldEntry()
    {
        _vm.NewCommand.Execute(null);
        _vm.Source = "moor";
        _vm.Target = "charneco";
        _vm.SaveCommand.Execute(null);
        _vm.SelectedEntry = _vm.Entries[0];
        _vm.RequestDeleteCommand.Execute(null);

        _vm.NewCommand.Execute(null);
        _vm.ConfirmDeleteCommand.Execute(null);

        Assert.Single(_glossary.GetByProject(_project.Id));
    }

    [Fact]
    public void Save_WithoutSourceOrTarget_ShowsError()
    {
        _vm.NewCommand.Execute(null);
        _vm.Source = "moor";
        _vm.SaveCommand.Execute(null);

        Assert.True(_vm.HasError);
        Assert.Equal("Origem e destino são obrigatórios.", _vm.ErrorMessage);
        Assert.True(_vm.IsEditing);
        Assert.Empty(_vm.Entries);
    }

    [Fact]
    public void Edit_UpdatesTheSelectedTerm()
    {
        _vm.NewCommand.Execute(null);
        _vm.Source = "moor";
        _vm.Target = "charneco";
        _vm.SaveCommand.Execute(null);
        _vm.SelectedEntry = _vm.Entries[0];

        _vm.EditCommand.Execute(null);
        _vm.Target = "mouro";
        _vm.SaveCommand.Execute(null);

        Assert.Equal("mouro", _glossary.GetByProject(_project.Id).Single().Target);
    }

    [Fact]
    public void Edit_ChangingSelectionDuringEdit_UpdatesTheCapturedTerm()
    {
        AddTerm("moor", "charneco");
        AddTerm("lord", "senhor");

        _vm.SelectedEntry = _vm.Entries.First(entry => entry.Source == "moor");
        _vm.EditCommand.Execute(null);
        _vm.Target = "MOURO";
        _vm.SelectedEntry = _vm.Entries.First(entry => entry.Source == "lord");
        _vm.SaveCommand.Execute(null);

        var entries = _glossary.GetByProject(_project.Id);
        Assert.Equal("MOURO", entries.Single(entry => entry.Source == "moor").Target);
        Assert.Equal("senhor", entries.Single(entry => entry.Source == "lord").Target);
    }

    [Fact]
    public void Delete_ChangingSelectionAfterRequest_DeletesTheRequestedTerm()
    {
        AddTerm("moor", "charneco");
        AddTerm("lord", "senhor");
        _vm.SelectedEntry = _vm.Entries.First(entry => entry.Source == "moor");

        _vm.RequestDeleteCommand.Execute(null);
        Assert.Contains("moor", _vm.DeletePrompt);
        _vm.SelectedEntry = _vm.Entries.First(entry => entry.Source == "lord");
        _vm.ConfirmDeleteCommand.Execute(null);

        var entries = _glossary.GetByProject(_project.Id);
        Assert.DoesNotContain(entries, entry => entry.Source == "moor");
        Assert.Contains(entries, entry => entry.Source == "lord");
    }

    private void AddTerm(string source, string target)
    {
        _vm.NewCommand.Execute(null);
        _vm.Source = source;
        _vm.Target = target;
        _vm.SaveCommand.Execute(null);
    }

    [Fact]
    public void Delete_RequiresConfirmation()
    {
        _vm.NewCommand.Execute(null);
        _vm.Source = "moor";
        _vm.Target = "charneco";
        _vm.SaveCommand.Execute(null);
        _vm.SelectedEntry = _vm.Entries[0];

        _vm.RequestDeleteCommand.Execute(null);
        Assert.True(_vm.IsConfirmingDelete);
        Assert.Single(_glossary.GetByProject(_project.Id));

        _vm.ConfirmDeleteCommand.Execute(null);
        Assert.False(_vm.IsConfirmingDelete);
        Assert.Empty(_glossary.GetByProject(_project.Id));
        Assert.Empty(_vm.Entries);
    }
}
