using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class ProjectSettingsServiceTests : IDisposable
{
    private readonly TestDatabase _test = new();

    public void Dispose() => _test.Dispose();

    [Fact]
    public void ValidDebounce_IsPersisted()
    {
        var projects = new ProjectRepository(_test.Db);
        var project = new Project { Name = "A" };
        projects.Create(project);

        var service = new ProjectSettingsService(projects);
        Assert.True(service.TrySetDebounce(project.Id, 900, "Dark"));

        var reloaded = projects.Get(project.Id);
        Assert.Equal(900, reloaded!.AutoSaveDebounceMs);
        Assert.Equal("Dark", reloaded.Theme);
    }

    [Fact]
    public void InvalidDebounce_IsRejectedAndKeepsStoredValue()
    {
        var projects = new ProjectRepository(_test.Db);
        var project = new Project { Name = "A" };
        projects.Create(project);

        var service = new ProjectSettingsService(projects);
        Assert.False(service.TrySetDebounce(project.Id, 2001, "System"));
        Assert.False(service.TrySetDebounce(project.Id, 499, "System"));

        var reloaded = projects.Get(project.Id);
        Assert.Equal(1500, reloaded!.AutoSaveDebounceMs);
    }

    [Fact]
    public void TmThreshold_IsPersistedAndValidated()
    {
        var projects = new ProjectRepository(_test.Db);
        var project = new Project { Name = "A" };
        projects.Create(project);

        var service = new ProjectSettingsService(projects);
        Assert.True(service.TrySetThreshold(project.Id, 0.85));
        Assert.False(service.TrySetThreshold(project.Id, 0.29));
        Assert.False(service.TrySetThreshold(project.Id, 1.01));

        var reloaded = projects.Get(project.Id);
        Assert.Equal(0.85, reloaded!.TmThreshold, 3);
    }

    [Fact]
    public void FixedContext_IsPersisted()
    {
        var projects = new ProjectRepository(_test.Db);
        var project = new Project { Name = "A" };
        projects.Create(project);

        var service = new ProjectSettingsService(projects);
        service.SetFixedContext(project.Id, "  The narrator is unreliable.  ");

        Assert.Equal("The narrator is unreliable.", projects.Get(project.Id)!.FixedContext);
    }

    [Fact]
    public void GlossaryThreshold_IsPersistedAndValidated()
    {
        var projects = new ProjectRepository(_test.Db);
        var project = new Project { Name = "A" };
        projects.Create(project);

        var service = new ProjectSettingsService(projects);
        Assert.True(service.TrySetGlossaryThreshold(project.Id, 0.80));
        Assert.False(service.TrySetGlossaryThreshold(project.Id, 0.79));
        Assert.False(service.TrySetGlossaryThreshold(project.Id, 0.91));

        var reloaded = projects.Get(project.Id);
        Assert.Equal(0.80, reloaded!.GlossaryThreshold, 3);
    }
}
