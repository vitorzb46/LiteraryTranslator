using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiteraryTranslator.Core.Data;
using LiteraryTranslator.Core.Models;
using LiteraryTranslator.Core.Services;

namespace LiteraryTranslator.ViewModels;

/// <summary>Translation memory hit shown in the side panel, with a one-click reuse action.</summary>
public sealed class TmSuggestionViewModel
{
    public TmSuggestionViewModel(TmCandidate candidate, Action<string> use)
    {
        Source = candidate.Source;
        Target = candidate.Target;
        Score = candidate.Score;
        UseCommand = new RelayCommand(() => use(candidate.Target));
    }

    public string Source { get; }

    public string Target { get; }

    public double Score { get; }

    public string ScoreLabel => $"{Score * 100:0}%";

    public IRelayCommand UseCommand { get; }
}

public sealed class GlossaryHitViewModel
{
    public GlossaryHitViewModel(GlossaryMatch match)
    {
        Source = match.Entry.Source;
        Target = match.Entry.Target;
        Note = match.Entry.Note;
        ScoreLabel = $"{match.Score * 100:0}%";
    }

    public string Source { get; }

    public string Target { get; }

    public string Note { get; }

    public string ScoreLabel { get; }
}

public sealed class QaIssueViewModel
{
    public QaIssueViewModel(QaIssue issue, int segmentNumber, Action goTo)
    {
        Message = issue.Message;
        IsBlocking = issue.IsBlocking;
        SegmentNumber = segmentNumber;
        GoToCommand = new RelayCommand(goTo);
    }

    public string Message { get; }

    public bool IsBlocking { get; }

    public int SegmentNumber { get; }

    public IRelayCommand GoToCommand { get; }
}
