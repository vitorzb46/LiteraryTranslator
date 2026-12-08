using LiteraryTranslator.Core.Data;
using Microsoft.Data.Sqlite;

namespace LiteraryTranslator.HeadlessTests;

internal sealed class TestDatabase : IDisposable
{
    public string Path { get; }

    public AppDatabase Db { get; }

    public TestDatabase()
    {
        Path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            "literarytranslator-headless-" + Guid.NewGuid().ToString("N") + ".db");
        Db = new AppDatabase(Path);
        Db.EnsureCreated();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { string.Empty, "-wal", "-shm" })
        {
            var file = Path + suffix;
            if (File.Exists(file))
            {
                try
                {
                    File.Delete(file);
                }
                catch
                {
                    // best effort cleanup
                }
            }
        }
    }
}
