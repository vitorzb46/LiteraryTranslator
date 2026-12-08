using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.ViewModels;

/// <summary>S7-9..11: one note in the editor's notes list.</summary>
public sealed partial class SegmentNoteViewModel : ObservableObject
{
    private readonly Action<SegmentNoteViewModel> _resolve;
    private readonly Action<SegmentNoteViewModel> _delete;

    public SegmentNoteViewModel(
        SegmentNote note,
        Action<SegmentNoteViewModel> resolve,
        Action<SegmentNoteViewModel> delete)
    {
        _resolve = resolve;
        _delete = delete;
        Id = note.Id;
        Text = note.Text;
        Author = note.Author;
        CreatedAt = note.CreatedAt;
        Resolved = note.Resolved;
    }

    public long Id { get; }

    public string Text { get; }

    public string Author { get; }

    public DateTimeOffset CreatedAt { get; }

    public bool Resolved { get; }

    public string Meta => $"{Author} · {CreatedAt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)}";

    public string ResolveLabel => Resolved ? "Reabrir" : "Resolver";

    [RelayCommand]
    private void Resolve() => _resolve(this);

    [RelayCommand]
    private void Delete() => _delete(this);
}
