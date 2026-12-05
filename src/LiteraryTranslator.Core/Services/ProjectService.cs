using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Core.Services;

public sealed class ProjectService
{
    private readonly ProjectRepository _projects;
    private readonly ProjectResourceRepository _resources;

    public ProjectService(ProjectRepository projects, ProjectResourceRepository resources)
    {
        _projects = projects;
        _resources = resources;
    }

    /// <summary>
    /// Creates the project and always records its dictionary and TM resources: empty (owner = the
    /// project itself) or linked to another project's resource (criteria 9/11).
    /// </summary>
    public Project Create(Project project, long? reuseGlossaryFromProjectId, long? reuseTmFromProjectId)
    {
        _projects.Create(project);

        // Store the resolved root owner so a chain (A←B←C) stays flat instead of nesting one level.
        var glossaryOwner = reuseGlossaryFromProjectId is { } glossarySource
            ? _resources.GetOwner(glossarySource, ProjectResourceRepository.Glossary)
            : project.Id;
        var tmOwner = reuseTmFromProjectId is { } tmSource
            ? _resources.GetOwner(tmSource, ProjectResourceRepository.TranslationMemory)
            : project.Id;

        _resources.Ensure(project.Id, ProjectResourceRepository.Glossary, glossaryOwner);
        _resources.Ensure(project.Id, ProjectResourceRepository.TranslationMemory, tmOwner);

        return project;
    }
}
