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

        _resources.Ensure(project.Id, ProjectResourceRepository.Glossary, reuseGlossaryFromProjectId ?? project.Id);
        _resources.Ensure(project.Id, ProjectResourceRepository.TranslationMemory, reuseTmFromProjectId ?? project.Id);

        return project;
    }
}
