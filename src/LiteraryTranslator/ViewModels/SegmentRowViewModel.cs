using CommunityToolkit.Mvvm.ComponentModel;
using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.ViewModels;

/// <summary>One row of the segment board. Mirrors the persisted segment it stands for.</summary>
public sealed partial class SegmentRowViewModel : ObservableObject
{
    [ObservableProperty]
    private string _target;

    [ObservableProperty]
    private SegmentStatus _status;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotes))]
    private int _noteCount;

    public bool HasNotes => NoteCount > 0;

    public SegmentRowViewModel(Segment segment, int number)
    {
        Number = number;
        Id = segment.Id;
        Source = segment.Source;
        _target = segment.Target;
        _status = segment.Status;
    }

    public int Number { get; }

    public long Id { get; }

    public string Source { get; }

    public void Sync(string target, SegmentStatus status)
    {
        Target = target;
        Status = status;
    }
}
