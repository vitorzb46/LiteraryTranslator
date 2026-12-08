using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class ResourceImportServiceTests : IDisposable
{
    private readonly TestDatabase _test = new();

    public void Dispose() => _test.Dispose();

    [Fact]
    public void ImportTm_ReadsTmxUnits()
    {
        var project = CreateProject();
        var path = WriteTemp(".tmx", """
            <?xml version="1.0" encoding="UTF-8"?>
            <tmx version="1.4">
              <header creationtool="test" creationtoolversion="1" segtype="sentence"
                      o-tmf="test" adminlang="en" srclang="en" datatype="plaintext"/>
              <body>
                <tu>
                  <tuv xml:lang="en"><seg>Hello world</seg></tuv>
                  <tuv xml:lang="pt-BR"><seg>Olá mundo</seg></tuv>
                </tu>
              </body>
            </tmx>
            """);

        try
        {
            var result = Service().ImportTm(project.Id, path, "en", "pt-BR");

            Assert.True(result.Success);
            Assert.Equal(1, result.TmUnits);
            Assert.Equal(1, new TmRepository(_test.Db).CountByProject(project.Id));
            var unit = Assert.Single(new TmRepository(_test.Db).GetByProject(project.Id));
            Assert.Equal("Hello world", unit.Source);
            Assert.Equal("Olá mundo", unit.Target);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ImportGlossary_ReadsTbxTerms()
    {
        var project = CreateProject();
        var path = WriteTemp(".tbx", """
            <?xml version="1.0" encoding="UTF-8"?>
            <martif type="TBX" xml:lang="en">
              <text>
                <body>
                  <termEntry id="1">
                    <langSet xml:lang="en"><tig><term>memory</term></tig></langSet>
                    <langSet xml:lang="pt-BR"><tig><term>memória</term></tig></langSet>
                  </termEntry>
                </body>
              </text>
            </martif>
            """);

        try
        {
            var result = Service().ImportGlossary(project.Id, path, "en", "pt-BR");

            Assert.True(result.Success);
            Assert.Equal(1, result.GlossaryEntries);
            Assert.Equal(1, new GlossaryRepository(_test.Db).CountByProject(project.Id));
            var entry = Assert.Single(new GlossaryRepository(_test.Db).GetByProject(project.Id));
            Assert.Equal("memory", entry.Source);
            Assert.Equal("memória", entry.Target);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Import_AutoDetectsByExtension()
    {
        var project = CreateProject();
        var path = WriteTemp(".unknownext", "<x/>");
        var tmx = WriteTemp(".tmx", Tmx("One", "Um"));

        try
        {
            var result = Service().ImportAuto(project.Id, path, "en", "pt-BR");
            Assert.False(result.Success);
            Assert.Equal(
                "Formato não suportado. Use .tmx (memória) ou .tbx (dicionário).",
                result.Error);

            var detected = Service().ImportAuto(project.Id, tmx, "en", "pt-BR");
            Assert.True(detected.Success);
            Assert.Equal(1, detected.TmUnits);
        }
        finally
        {
            File.Delete(path);
            File.Delete(tmx);
        }
    }

    [Fact]
    public void ImportGlossary_ReadsTheDescripNote()
    {
        var project = CreateProject();
        var path = WriteTemp(".tbx", """
            <?xml version="1.0" encoding="UTF-8"?>
            <martif type="TBX-Basic" xml:lang="en">
              <text><body><termEntry>
                <langSet xml:lang="en"><tig><term>moor</term></tig></langSet>
                <langSet xml:lang="pt-BR"><tig><term>charneco</term><descrip>nota</descrip></tig></langSet>
              </termEntry></body></text>
            </martif>
            """);

        try
        {
            var result = Service().ImportGlossary(project.Id, path, "en", "pt-BR");

            Assert.True(result.Success);
            Assert.Equal("nota", new GlossaryRepository(_test.Db).GetByProject(project.Id).Single().Note);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Validate_RejectsAFileWithTheWrongRoot()
    {
        var path = WriteTemp(".tmx", "<martif><text/></martif>");

        try
        {
            var result = Service().Validate(path);

            Assert.False(result.Success);
            Assert.Contains("raiz", result.Error);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ImportMany_WithAnInvalidFile_ImportsNothing()
    {
        var project = CreateProject();
        var valid = WriteTemp(".tmx", Tmx("Hello", "Olá"));
        var invalid = WriteTemp(".tmx", "<tmx><body>");

        try
        {
            var result = Service().ImportMany(project.Id, new[] { valid, invalid }, "en", "pt-BR");

            Assert.False(result.Success);
            Assert.Equal(0, new TmRepository(_test.Db).CountByProject(project.Id));
        }
        finally
        {
            File.Delete(valid);
            File.Delete(invalid);
        }
    }

    [Fact]
    public void ImportMany_WithTwoValidFiles_ImportsBoth()
    {
        var project = CreateProject();
        var first = WriteTemp(".tmx", Tmx("One", "Um"));
        var second = WriteTemp(".tmx", Tmx("Two", "Dois"));

        try
        {
            var result = Service().ImportMany(project.Id, new[] { first, second }, "en", "pt-BR");

            Assert.True(result.Success);
            Assert.Equal(2, result.TmUnits);
            Assert.Equal(2, new TmRepository(_test.Db).CountByProject(project.Id));
            Assert.Equal(
                new[] { "One", "Two" },
                new TmRepository(_test.Db).GetByProject(project.Id).Select(u => u.Source));
        }
        finally
        {
            File.Delete(first);
            File.Delete(second);
        }
    }

    private static string Tmx(string source, string target) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <tmx version="1.4">
          <header creationtool="test" creationtoolversion="1" segtype="sentence"
                  o-tmf="test" adminlang="en" srclang="en" datatype="plaintext"/>
          <body>
            <tu>
              <tuv xml:lang="en"><seg>{source}</seg></tuv>
              <tuv xml:lang="pt-BR"><seg>{target}</seg></tuv>
            </tu>
          </body>
        </tmx>
        """;

    private Project CreateProject()
    {
        var project = new Project { Name = "A" };
        new ProjectRepository(_test.Db).Create(project);
        return project;
    }

    private ResourceImportService Service()
        => new(new GlossaryRepository(_test.Db), new TmRepository(_test.Db));

    private static string WriteTemp(string extension, string content)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + extension);
        File.WriteAllText(path, content);
        return path;
    }
}
