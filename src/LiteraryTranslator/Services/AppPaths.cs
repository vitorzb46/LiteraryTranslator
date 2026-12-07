namespace LiteraryTranslator.Services;

public static class AppPaths
{
    public static string DataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiteraryTranslator");

    public static string DatabasePath
    {
        get
        {
            var directory = DataDirectory;
            Directory.CreateDirectory(directory);
            return Path.Combine(directory, "library.db");
        }
    }

    /// <summary>Folder with the Hunspell dictionaries (<c>&lt;lang&gt;.dic</c>/<c>.aff</c>).</summary>
    public static string DictionariesDirectory
    {
        get
        {
            var directory = Path.Combine(DataDirectory, "Dictionaries");
            Directory.CreateDirectory(directory);
            return directory;
        }
    }

    /// <summary>Default backup folder; the user can point it elsewhere in the backup window.</summary>
    public static string BackupDirectory
    {
        get
        {
            var directory = Path.Combine(DataDirectory, "Backups");
            Directory.CreateDirectory(directory);
            return directory;
        }
    }
}
