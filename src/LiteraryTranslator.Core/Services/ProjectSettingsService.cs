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

    /// <summary>S4-19/20: the project's additional context is free text and feeds the stable prefix.</summary>
    public void SetFixedContext(long projectId, string? context)
        => _projects.UpdateFixedContext(projectId, context?.Trim() ?? string.Empty);

    /// <summary>Per-project cost symbol; empty falls back to the global setting.</summary>
    public void SetCurrencySymbol(long projectId, string? symbol)
        => _projects.UpdateCurrencySymbol(projectId, symbol?.Trim() ?? string.Empty);

    public const double DefaultTmThreshold = 0.70;
    public const double MinTmThreshold = 0.30;
    public const double MaxTmThreshold = 1.00;

    /// <summary>
    /// Criteria 8 (S3): the TM threshold is per project, 0.30–1.00, default 0.70; a value outside the
    /// range is rejected and the stored value is kept.
    /// </summary>
    public bool TrySetThreshold(long projectId, double threshold)
    {
        if (threshold < MinTmThreshold || threshold > MaxTmThreshold)
        {
            return false;
        }

        _projects.UpdateThreshold(projectId, threshold);
        return true;
    }

    public const double DefaultGlossaryThreshold = 0.85;
    public const double MinGlossaryThreshold = 0.80;
    public const double MaxGlossaryThreshold = 0.90;

    /// <summary>
    /// Criteria 3 (S3): the dictionary Jaro-Winkler threshold is per project, 0.80–0.90, default 0.85;
    /// a value outside the range is rejected and the stored value is kept.
    /// </summary>
    public bool TrySetGlossaryThreshold(long projectId, double threshold)
    {
        if (threshold < MinGlossaryThreshold || threshold > MaxGlossaryThreshold)
        {
            return false;
        }

        _projects.UpdateGlossaryThreshold(projectId, threshold);
        return true;
    }
}
