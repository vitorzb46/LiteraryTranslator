using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

public sealed class ProjectService
{
    private readonly ProjectRepository _projects;
    private readonly GlossaryRepository _glossary;
    private readonly TmRepository _translationMemory;

    public ProjectService(ProjectRepository projects, GlossaryRepository glossary, TmRepository translationMemory)
    {
        _projects = projects;
        _glossary = glossary;
        _translationMemory = translationMemory;
    }

    /// <summary>
    /// Creates the project. A project always owns an (possibly empty) dictionary and TM;
    /// reusing another project's resources copies them into the new project.
    /// </summary>
    public Project Create(Project project, long? reuseResourcesFromProjectId)
    {
        _projects.Create(project);

        if (reuseResourcesFromProjectId is long sourceId && sourceId != project.Id)
        {
            _glossary.CloneFromProject(sourceId, project.Id);
            _translationMemory.CloneFromProject(sourceId, project.Id);
        }

        return project;
    }
}
