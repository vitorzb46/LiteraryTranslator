using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.ViewModels;

public partial class GlossaryViewModel : ObservableObject
{
    private readonly GlossaryRepository _glossary;
    private readonly long _projectId;
    private GlossaryEntry? _editingEntry;
    private GlossaryEntry? _pendingDelete;

    [ObservableProperty]
    private GlossaryEntry? _selectedEntry;

    [ObservableProperty]
    private string _source = string.Empty;

    [ObservableProperty]
    private string _target = string.Empty;

    [ObservableProperty]
    private string _note = string.Empty;

    [ObservableProperty]
    private bool _isEditing;

    [ObservableProperty]
    private bool _isConfirmingDelete;

    [ObservableProperty]
    private string _deletePrompt = string.Empty;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private bool _hasError;

    public GlossaryViewModel(GlossaryRepository glossary, long projectId)
    {
        _glossary = glossary;
        _projectId = projectId;
        Reload();
    }

    public ObservableCollection<GlossaryEntry> Entries { get; } = new();

    public bool HasEntries => Entries.Count > 0;

    public bool IsListEnabled => !IsEditing && !IsConfirmingDelete;

    public void Reload()
    {
        Entries.Clear();
        foreach (var entry in _glossary.GetByProject(_projectId))
        {
            Entries.Add(entry);
        }

        OnPropertyChanged(nameof(HasEntries));
    }

    /// <summary>Starts a new term, optionally pre-filling the source (Termo) or target (Equivalente).</summary>
    public void StartNew(string? source = null, string? target = null)
    {
        _editingEntry = null;
        SelectedEntry = null;
        Source = source ?? string.Empty;
        Target = target ?? string.Empty;
        Note = string.Empty;
        IsEditing = true;
        IsConfirmingDelete = false;
        _pendingDelete = null;
        ErrorMessage = null;
    }

    [RelayCommand]
    private void New() => StartNew();

    [RelayCommand]
    private void Edit()
    {
        if (SelectedEntry is null)
        {
            return;
        }

        // Capture the entry being edited: changing the list selection mid-edit must not retarget Save.
        _editingEntry = SelectedEntry;
        Source = _editingEntry.Source;
        Target = _editingEntry.Target;
        Note = _editingEntry.Note;
        IsEditing = true;
        IsConfirmingDelete = false;
        _pendingDelete = null;
        ErrorMessage = null;
    }

    [RelayCommand]
    private void CancelEdit()
    {
        _editingEntry = null;
        IsEditing = false;
        ErrorMessage = null;
    }

    [RelayCommand]
    private void Save()
    {
        if (string.IsNullOrWhiteSpace(Source) || string.IsNullOrWhiteSpace(Target))
        {
            ErrorMessage = "Origem e destino são obrigatórios.";
            return;
        }

        if (_editingEntry is null)
        {
            _glossary.Create(new GlossaryEntry
            {
                ProjectId = _projectId,
                Source = Source.Trim(),
                Target = Target.Trim(),
                Note = Note.Trim()
            });
        }
        else
        {
            _editingEntry.Source = Source.Trim();
            _editingEntry.Target = Target.Trim();
            _editingEntry.Note = Note.Trim();
            _glossary.Update(_editingEntry);
            _editingEntry = null;
        }

        IsEditing = false;
        SelectedEntry = null;
        ErrorMessage = null;
        Reload();
    }

    [RelayCommand]
    private void RequestDelete()
    {
        if (SelectedEntry is null)
        {
            return;
        }

        // Capture the target now: the confirmation card must delete the term it names.
        _pendingDelete = SelectedEntry;
        DeletePrompt = $"Excluir “{_pendingDelete.Source}” → “{_pendingDelete.Target}”?";
        IsConfirmingDelete = true;
    }

    [RelayCommand]
    private void ConfirmDelete()
    {
        if (_pendingDelete is null)
        {
            IsConfirmingDelete = false;
            return;
        }

        _glossary.Delete(_pendingDelete.Id);
        _pendingDelete = null;
        SelectedEntry = null;
        IsConfirmingDelete = false;
        Reload();
    }

    [RelayCommand]
    private void CancelDelete()
    {
        _pendingDelete = null;
        IsConfirmingDelete = false;
    }

    partial void OnErrorMessageChanged(string? value) => HasError = !string.IsNullOrEmpty(value);

    partial void OnIsEditingChanged(bool value) => OnPropertyChanged(nameof(IsListEnabled));

    partial void OnIsConfirmingDeleteChanged(bool value) => OnPropertyChanged(nameof(IsListEnabled));
}
