namespace LiteraryTranslator.Core.Services;

/// <summary>
/// S5-7/8: manual and daily per-project backups. A daily backup is written at most once per day;
/// a missed day is caught up on the next run when the last copy is older than 24 hours.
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

            var latest = Directory
                .EnumerateFiles(directory, $"project-{projectId}-*.db")
                .Select(File.GetLastWriteTimeUtc)
                .DefaultIfEmpty(DateTime.MinValue)
                .Max();

            if (latest != DateTime.MinValue && now.UtcDateTime - latest < TimeSpan.FromHours(24))
            {
                return ExportResult.Ok();
            }

            return _snapshots.CreateSnapshot(projectId, today, Path.ChangeExtension(today, ".json"));
        }
        catch (Exception exception)
        {
            return ExportResult.Fail($"Falha no backup diário: {exception.Message}");
        }
    }
}
