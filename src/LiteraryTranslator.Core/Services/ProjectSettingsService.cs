using LiteraryTranslator.Core.Data;

namespace LiteraryTranslator.Core.Services;

public sealed class ProjectSettingsService
{
    private readonly ProjectRepository _projects;

    public ProjectSettingsService(ProjectRepository projects) => _projects = projects;

    /// <summary>
    /// Criteria 31/32: the debounce is user-configurable; a value outside 500–2000 ms is rejected
    /// and the stored value is kept.
    /// </summary>
    public bool TrySetDebounce(long projectId, int debounceMilliseconds, string theme)
    {
        if (!AutosaveSettings.IsValidDebounce(debounceMilliseconds))
        {
            return false;
        }

        _projects.UpdatePreferences(projectId, debounceMilliseconds, theme);
        return true;
    }
}
