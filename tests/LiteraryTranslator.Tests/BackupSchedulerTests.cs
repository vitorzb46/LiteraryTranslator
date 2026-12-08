using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class BackupSchedulerTests : IDisposable
{
    private readonly TestDatabase _test = new();
    private readonly Project _project;
    private readonly string _directory;

    public BackupSchedulerTests()
    {
        _project = new Project { Name = "A" };
        new ProjectRepository(_test.Db).Create(_project);
        _directory = Path.Combine(Path.GetTempPath(), "lt-scheduler-" + Guid.NewGuid().ToString("N"));
    }

    public void Dispose()
    {
        _test.Dispose();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    [Fact]
    public void RunsOncePerDayAndAgainAfterMidnight()
    {
        var now = new DateTimeOffset(2026, 12, 8, 23, 0, 0, TimeSpan.FromHours(-3));
        var scheduler = new BackupScheduler(
            new BackupService(new ProjectSnapshotService(_test.Db)),
            () => now);

        Assert.True(scheduler.IsDue(now));
        scheduler.RunOnce(new[] { _project }, _directory);
        Assert.False(scheduler.IsDue(now));
        Assert.True(File.Exists(Path.Combine(_directory, $"project-{_project.Id}-20261208.db")));

        // Just after midnight: the previous copy is only ~1 hour old, but the new date must be written.
        now = new DateTimeOffset(2026, 12, 9, 0, 10, 0, TimeSpan.FromHours(-3));

        Assert.True(scheduler.IsDue(now));
        scheduler.RunOnce(new[] { _project }, _directory);
        Assert.False(scheduler.IsDue(now));
        Assert.True(File.Exists(Path.Combine(_directory, $"project-{_project.Id}-20261209.db")));
    }
}
