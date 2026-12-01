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
}
