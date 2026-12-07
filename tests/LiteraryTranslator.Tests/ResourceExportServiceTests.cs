using System.Xml.Linq;
using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class ResourceExportServiceTests : IDisposable
{
    private readonly TestDatabase _test = new();
    private readonly Project _project;
    private readonly TmRepository _tm;
    private readonly GlossaryRepository _glossary;
    private readonly ResourceExportService _export;

    public ResourceExportServiceTests()
    {
        _project = new Project { Name = "A" };
        new ProjectRepository(_test.Db).Create(_project);
        _tm = new TmRepository(_test.Db);
        _glossary = new GlossaryRepository(_test.Db);
        _export = new ResourceExportService(_tm, _glossary);
    }

    public void Dispose() => _test.Dispose();

    [Fact]
    public void ExportTm_WritesAValidHeaderAndRoundTrips()
    {
        _tm.Create(new TmUnit { ProjectId = _project.Id, Source = "Hello world.", Target = "Olá mundo." });
        _tm.Create(new TmUnit { ProjectId = _project.Id, Source = "Second.", Target = "Segundo." });
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".tmx");

        try
        {
            var result = _export.ExportTm(_project.Id, path, "en", "pt-BR");
            Assert.True(result.Success);

            var document = XDocument.Load(path);
            var header = document.Root!.Element("header")!;
            Assert.Equal("tmx", document.Root.Name.LocalName);
            Assert.Equal("1.4", document.Root.Attribute("version")!.Value);
            Assert.Equal("LiteraryTranslator", header.Attribute("creationtool")!.Value);
            Assert.Equal("en", header.Attribute("srclang")!.Value);
            Assert.Equal("plaintext", header.Attribute("datatype")!.Value);
            Assert.Equal("sentence", header.Attribute("segtype")!.Value);
            Assert.Equal(2, document.Root.Descendants("tu").Count());

            var target = new Project { Name = "B" };
            new ProjectRepository(_test.Db).Create(target);
            var imported = new ResourceImportService(_glossary, _tm).ImportTm(target.Id, path, "en", "pt-BR");

            Assert.True(imported.Success);
            Assert.Equal(2, _tm.CountByProject(target.Id));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
