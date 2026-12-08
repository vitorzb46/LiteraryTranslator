using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

/// <summary>
/// S5-8: runs the per-project daily backup at most once per local day. The clock is injectable so
/// the timer/startup path can be tested without waiting for midnight.
/// </summary>
public sealed class BackupScheduler
{
    private readonly BackupService _backups;
    private readonly Func<DateTimeOffset> _now;
    private readonly object _gate = new();
    private DateTimeOffset? _lastRun;

    public BackupScheduler(BackupService backups, Func<DateTimeOffset>? now = null)
    {
        _backups = backups;
        _now = now ?? (() => DateTimeOffset.Now);
    }

    public bool IsDue(DateTimeOffset now) => _lastRun is null || now.Date > _lastRun.Value.Date;

    public void RunOnce(IReadOnlyList<Project> projects, string directory)
    {
        lock (_gate)
        {
            var now = _now();
            if (!IsDue(now))
            {
                return;
            }

            _lastRun = now;
            foreach (var project in projects)
            {
                try
                {
                    _backups.EnsureDailyBackup(project.Id, directory, now);
                }
                catch
                {
                    // A backup failure must never block the editor.
                }
            }
        }
    }
}
