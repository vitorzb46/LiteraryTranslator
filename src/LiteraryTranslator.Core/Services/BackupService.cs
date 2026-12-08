namespace LiteraryTranslator.Core.Services;

/// <summary>
/// S5-7/8: manual and daily per-project backups. A daily backup is written at most once per date;
/// the date in the file name is the gate, so a run just after midnight still writes the new day.
/// </summary>
public sealed class BackupService
{
    private readonly ProjectSnapshotService _snapshots;

    public BackupService(ProjectSnapshotService snapshots) => _snapshots = snapshots;

    public ExportResult CreateManualBackup(long projectId, string directory, DateTimeOffset now)
    {
        try
        {
            Directory.CreateDirectory(directory);
            var baseName = $"project-{projectId}-{now:yyyyMMdd'T'HHmmss}";
            return _snapshots.CreateSnapshot(
                projectId,
                Path.Combine(directory, baseName + ".db"),
                Path.Combine(directory, baseName + ".json"));
        }
        catch (Exception exception)
        {
            return ExportResult.Fail($"Falha ao criar o backup: {exception.Message}");
        }
    }

    public ExportResult EnsureDailyBackup(long projectId, string directory, DateTimeOffset now)
    {
        try
        {
            Directory.CreateDirectory(directory);

            var today = Path.Combine(directory, $"project-{projectId}-{now:yyyyMMdd}.db");
            if (File.Exists(today))
            {
                if (_snapshots.TryValidate(today, out _))
                {
                    return ExportResult.Ok();
                }

                File.Delete(today);
                var settings = Path.ChangeExtension(today, ".json");
                if (File.Exists(settings))
                {
                    File.Delete(settings);
                }
            }

            // One copy per date: the date in the file name is the gate. A 24-hour age check would
            // skip the new day when yesterday's copy is less than 24 hours old (23:00 -> 00:10).
            return _snapshots.CreateSnapshot(projectId, today, Path.ChangeExtension(today, ".json"));
        }
        catch (Exception exception)
        {
            return ExportResult.Fail($"Falha no backup diário: {exception.Message}");
        }
    }
}
