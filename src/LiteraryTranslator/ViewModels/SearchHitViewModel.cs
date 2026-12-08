using CommunityToolkit.Mvvm.Input;
using LiteraryTranslator.Core.Services;

namespace LiteraryTranslator.ViewModels;

/// <summary>S7-2/3: one search result in the editor's search flyout.</summary>
public sealed class SearchHitViewModel
{
    public SearchHitViewModel(SearchHit hit, Action<SearchHitViewModel> activate)
    {
        Hit = hit;
        ActivateCommand = new RelayCommand(() => activate(this));
    }

    public SearchHit Hit { get; }

    public string OrdinalLabel => $"#{Hit.Ordinal + 1}";

    public string OccurrenceLabel => $"#{Hit.Occurrence}";

    public string FieldLabel => Hit.Field == SearchService.Original ? "original" : "traduzido";

    public string Context => Hit.Context;

    public IRelayCommand ActivateCommand { get; }
}
