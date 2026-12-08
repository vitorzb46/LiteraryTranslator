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
    public void ExportGlossary_WritesTheDescripNote()
    {
        _glossary.Create(new GlossaryEntry
        {
            ProjectId = _project.Id,
            Source = "moor",
            Target = "charneco",
            Note = "nota"
        });
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".tbx");

        try
        {
            Assert.True(_export.ExportGlossary(_project.Id, path, "en", "pt-BR").Success);
            var text = File.ReadAllText(path);

            Assert.Contains("<descrip>nota</descrip>", text);
            Assert.Contains("<term>charneco</term>", text);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void MalformedTmx_FailsWithPositionAndImportsNothing()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".tmx");
        File.WriteAllText(path, "<tmx><body><tu>");

        try
        {
            var result = new ResourceImportService(_glossary, _tm).ImportTm(_project.Id, path, "en", "pt-BR");

            Assert.False(result.Success);
            Assert.Contains("linha", result.Error!);
            Assert.Equal(0, _tm.CountByProject(_project.Id));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void MalformedTbx_FailsWithPositionAndImportsNothing()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".tbx");
        File.WriteAllText(path, "<martif><text><body>");

        try
        {
            var result = new ResourceImportService(_glossary, _tm).ImportGlossary(_project.Id, path, "en", "pt-BR");

            Assert.False(result.Success);
            Assert.Contains("linha", result.Error!);
            Assert.Equal(0, _glossary.CountByProject(_project.Id));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ExportGlossary_WritesTbxAndRoundTrips()
    {
        _glossary.Create(new GlossaryEntry { ProjectId = _project.Id, Source = "moor", Target = "charneco" });
        _glossary.Create(new GlossaryEntry { ProjectId = _project.Id, Source = "lord", Target = "senhor" });
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".tbx");

        try
        {
            var result = _export.ExportGlossary(_project.Id, path, "en", "pt-BR");
            Assert.True(result.Success);

            var document = XDocument.Load(path);
            Assert.Equal("martif", document.Root!.Name.LocalName);
            Assert.Equal("TBX-Basic", document.Root.Attribute("type")!.Value);
            Assert.Equal(2, document.Root.Descendants("termEntry").Count());
            var terms = document.Root.Descendants("term").Select(term => term.Value).ToList();
            Assert.Contains("moor", terms);
            Assert.Contains("charneco", terms);

            var target = new Project { Name = "B" };
            new ProjectRepository(_test.Db).Create(target);
            var imported = new ResourceImportService(_glossary, _tm).ImportGlossary(target.Id, path, "en", "pt-BR");

            Assert.True(imported.Success);
            Assert.Equal(2, _glossary.CountByProject(target.Id));
        }
        finally
        {
            File.Delete(path);
        }
    }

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
