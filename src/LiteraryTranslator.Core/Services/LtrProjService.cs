using System.IO.Compression;
using System.Text.Json;
using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

/// <summary>
/// S5-10..12: a .ltrproj is a zip with a per-project SQLite database, settings.json, and optionally
/// the TMX/TBX snapshots. Import validates both required entries and the database integrity.
/// </summary>
public sealed class LtrProjService
{
    private readonly ProjectSnapshotService _snapshots;
    private readonly ResourceExportService _export;

    public LtrProjService(ProjectSnapshotService snapshots, ResourceExportService export)
    {
        _snapshots = snapshots;
        _export = export;
    }

    public ExportResult Export(Project project, string path, bool includeTmx, bool includeTbx)
    {
        var temporaryDirectory = Directory.CreateTempSubdirectory("ltrproj-").FullName;
        try
        {
            var database = Path.Combine(temporaryDirectory, "project.db");
            var settings = Path.Combine(temporaryDirectory, "settings.json");
            var snapshot = _snapshots.CreateSnapshot(project.Id, database, settings);
            if (!snapshot.Success)
            {
                return snapshot;
            }

            if (includeTmx)
            {
                var tmx = _export.ExportTm(
                    project.Id,
                    Path.Combine(temporaryDirectory, "project.tmx"),
                    project.SourceLanguage,
                    project.TargetLanguage);
                if (!tmx.Success)
                {
                    return tmx;
                }
            }

            if (includeTbx)
            {
                var tbx = _export.ExportGlossary(
                    project.Id,
                    Path.Combine(temporaryDirectory, "glossary.tbx"),
                    project.SourceLanguage,
                    project.TargetLanguage);
                if (!tbx.Success)
                {
                    return tbx;
                }
            }

            var destinationDirectory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(destinationDirectory))
            {
                Directory.CreateDirectory(destinationDirectory);
            }

            var temporaryZip = path + ".tmp";
            try
            {
                ZipFile.CreateFromDirectory(temporaryDirectory, temporaryZip);
                File.Move(temporaryZip, path, overwrite: true);
                return ExportResult.Ok();
            }
            catch
            {
                TryDeleteFile(temporaryZip);
                throw;
            }
        }
        catch (Exception exception)
        {
            return ExportResult.Fail($"Falha ao exportar o .ltrproj: {exception.Message}");
        }
        finally
        {
            TryDelete(temporaryDirectory);
        }
    }

    public SnapshotImportResult Import(string path, AppDatabase target)
    {
        var temporaryDirectory = Directory.CreateTempSubdirectory("ltrproj-import-").FullName;
        try
        {
            ZipFile.ExtractToDirectory(path, temporaryDirectory);

            var database = Path.Combine(temporaryDirectory, "project.db");
            var settings = Path.Combine(temporaryDirectory, "settings.json");
            if (!File.Exists(database) || !File.Exists(settings))
            {
                return new SnapshotImportResult(
                    false,
                    0,
                    "O .ltrproj precisa conter project.db e settings.json.");
            }

            try
            {
                using var _ = JsonDocument.Parse(File.ReadAllText(settings));
            }
            catch (JsonException)
            {
                return new SnapshotImportResult(false, 0, "O settings.json do .ltrproj é inválido.");
            }

            return _snapshots.Import(database, target);
        }
        catch (Exception exception)
        {
            return new SnapshotImportResult(false, 0, $"Falha ao importar o .ltrproj: {exception.Message}");
        }
        finally
        {
            TryDelete(temporaryDirectory);
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Best effort; the next export overwrites the temp file.
        }
    }

    private static void TryDelete(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch
        {
            // Best effort: the OS cleans the temp directory later.
        }
    }
}
