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

    public void Reload()
    {
        Entries.Clear();
        foreach (var entry in _glossary.GetByProject(_projectId))
        {
            Entries.Add(entry);
        }
    }

    [RelayCommand]
    private void New()
    {
        SelectedEntry = null;
        Source = string.Empty;
        Target = string.Empty;
        Note = string.Empty;
        IsEditing = true;
        IsConfirmingDelete = false;
        ErrorMessage = null;
    }

    [RelayCommand]
    private void Edit()
    {
        if (SelectedEntry is null)
        {
            return;
        }

        Source = SelectedEntry.Source;
        Target = SelectedEntry.Target;
        Note = SelectedEntry.Note;
        IsEditing = true;
        IsConfirmingDelete = false;
        ErrorMessage = null;
    }

    [RelayCommand]
    private void CancelEdit()
    {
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

        if (SelectedEntry is null)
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
            SelectedEntry.Source = Source.Trim();
            SelectedEntry.Target = Target.Trim();
            SelectedEntry.Note = Note.Trim();
            _glossary.Update(SelectedEntry);
        }

        IsEditing = false;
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

        IsConfirmingDelete = true;
    }

    [RelayCommand]
    private void ConfirmDelete()
    {
        if (SelectedEntry is null)
        {
            return;
        }

        _glossary.Delete(SelectedEntry.Id);
        SelectedEntry = null;
        IsConfirmingDelete = false;
        Reload();
    }

    [RelayCommand]
    private void CancelDelete() => IsConfirmingDelete = false;

    partial void OnErrorMessageChanged(string? value) => HasError = !string.IsNullOrEmpty(value);
}
