using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;

namespace LiteraryTranslator.ViewModels;

/// <summary>Project settings edited from the library screen (name/languages are fixed at creation).</summary>
public sealed partial class ProjectSettingsViewModel : ObservableObject
{
    private readonly ProjectRepository _projects;
    private readonly ProjectSettingsService _settings;
    private readonly Project _project;

    public ProjectSettingsViewModel(ProjectRepository projects, Project project)
    {
        _projects = projects;
        _settings = new ProjectSettingsService(projects);
        _project = project;

        _debounceMs = project.AutoSaveDebounceMs;
        _selectedSegmentationOption = SegmentationOptions.First(option => option.Mode == project.Segmentation);
        _selectedTmThreshold = TmThresholdOptions.FirstOrDefault(
            option => Math.Abs(option.Value - project.TmThreshold) < 0.001) ?? TmThresholdOptions[0];
        _selectedGlossaryThreshold = GlossaryThresholdOptions.FirstOrDefault(
            option => Math.Abs(option.Value - project.GlossaryThreshold) < 0.001) ?? GlossaryThresholdOptions[0];
        _fixedContext = project.FixedContext;
        _currencySymbol = project.CurrencySymbol;
    }

    [ObservableProperty]
    private int _debounceMs;

    [ObservableProperty]
    private SegmentationOption _selectedSegmentationOption;

    [ObservableProperty]
    private ThresholdOption _selectedTmThreshold;

    [ObservableProperty]
    private ThresholdOption _selectedGlossaryThreshold;

    [ObservableProperty]
    private string _fixedContext = string.Empty;

    [ObservableProperty]
    private string _currencySymbol = string.Empty;

    public IReadOnlyList<int> DebounceOptions { get; } = new[] { 500, 1000, 1500, 2000 };

    public IReadOnlyList<SegmentationOption> SegmentationOptions { get; } = new[]
    {
        new SegmentationOption(SegmentationMode.Paragraphs, "Parágrafos"),
        new SegmentationOption(SegmentationMode.Sentences, "Sentenças")
    };

    public IReadOnlyList<ThresholdOption> TmThresholdOptions { get; } = new[]
    {
        new ThresholdOption(0.30, "30%"),
        new ThresholdOption(0.50, "50%"),
        new ThresholdOption(0.60, "60%"),
        new ThresholdOption(0.70, "70%"),
        new ThresholdOption(0.80, "80%"),
        new ThresholdOption(0.90, "90%"),
        new ThresholdOption(1.00, "100%")
    };

    public IReadOnlyList<ThresholdOption> GlossaryThresholdOptions { get; } = new[]
    {
        new ThresholdOption(0.80, "80%"),
        new ThresholdOption(0.85, "85%"),
        new ThresholdOption(0.90, "90%")
    };

    partial void OnDebounceMsChanged(int value)
        => _settings.TrySetDebounce(_project.Id, value, _project.Theme);

    partial void OnSelectedSegmentationOptionChanged(SegmentationOption value)
    {
        _projects.UpdateSegmentation(_project.Id, value.Mode);
        _project.Segmentation = value.Mode;
    }

    partial void OnSelectedTmThresholdChanged(ThresholdOption value)
        => _settings.TrySetThreshold(_project.Id, value.Value);

    partial void OnSelectedGlossaryThresholdChanged(ThresholdOption value)
        => _settings.TrySetGlossaryThreshold(_project.Id, value.Value);

    [RelayCommand]
    private void SaveContext()
    {
        var value = FixedContext.Trim();
        _settings.SetFixedContext(_project.Id, value);
        _project.FixedContext = value;
        FixedContext = value;
    }

    [RelayCommand]
    private void SaveCurrency()
    {
        var value = CurrencySymbol.Trim();
        if (value.Length > 8)
        {
            return;
        }

        _settings.SetCurrencySymbol(_project.Id, value);
        _project.CurrencySymbol = value;
        CurrencySymbol = value;
    }
}
