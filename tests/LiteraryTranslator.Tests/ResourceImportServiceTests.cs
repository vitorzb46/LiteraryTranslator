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

        try
        {
            var result = Service().ImportAuto(project.Id, path, "en", "pt-BR");
            Assert.False(result.Success);
        }
        finally
        {
            File.Delete(path);
        }
    }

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
