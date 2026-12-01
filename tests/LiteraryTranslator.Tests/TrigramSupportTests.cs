using LiteraryTranslator.Core.Models;
using Xunit;

namespace LiteraryTranslator.Tests;

public class TrigramSupportTests : IDisposable
{
    private readonly TestDatabase _test = new();

    public void Dispose() => _test.Dispose();

    [Fact]
    public void Schema_CreatesTrigramFtsTable()
    {
        using var connection = _test.Db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM tm_units_fts;";

        Assert.Equal(0L, (long)(command.ExecuteScalar() ?? 0L));
    }

    [Fact]
    public void Fts_MatchesSubstringOfSeededTmUnit()
    {
        var projects = new Core.Data.ProjectRepository(_test.Db);
        var project = new Core.Models.Project { Name = "A" };
        projects.Create(project);

        var tm = new Core.Data.TmRepository(_test.Db);
        tm.Create(new TmUnit { ProjectId = project.Id, Source = "the memory palace", Target = "o palácio da memória" });

        using var connection = _test.Db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM tm_units_fts WHERE tm_units_fts MATCH $term;";
        command.Parameters.AddWithValue("$term", "mem");

        Assert.Equal(1L, (long)(command.ExecuteScalar() ?? 0L));
    }
}
