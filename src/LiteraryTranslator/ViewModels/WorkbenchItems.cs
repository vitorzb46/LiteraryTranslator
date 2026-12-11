using Avalonia.Media;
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

public sealed class TmSearchHitViewModel
{
    public TmSearchHitViewModel(TmTextHit hit, Action<string> use)
    {
        SourceContext = hit.SourceContext;
        TargetContext = hit.TargetContext;
        ScoreLabel = $"{hit.Score * 100:0}%";
        UseCommand = new RelayCommand(() => use(hit.Unit.Target));
    }

    public string SourceContext { get; }

    public string TargetContext { get; }

    public string ScoreLabel { get; }

    public IRelayCommand UseCommand { get; }
}

/// <summary>One neighbouring segment in the restored context view; the current one is bold.</summary>
public sealed record ContextLineViewModel(string Text, bool IsCurrent)
{
    public FontWeight FontWeight => IsCurrent ? FontWeight.Bold : FontWeight.Normal;
}

public sealed class GlossaryHitViewModel
{
    public GlossaryHitViewModel(GlossaryMatch match, int number)
    {
        Number = number;
        Source = match.Entry.Source;
        Target = match.Entry.Target;
        Note = match.Entry.Note;
        ScoreLabel = $"{match.Score * 100:0}%";
    }

    public int Number { get; }

    public string NumberLabel => $"{Number}.";

    public string ShortcutLabel => Number <= 9 ? $"Ctrl+{Number}" : "Sem atalho";

    public string Source { get; }

    public string Target { get; }

    public string Note { get; }

    public string ScoreLabel { get; }
}

public sealed class ChapterQaGroupViewModel
{
    public ChapterQaGroupViewModel(ChapterQaGroup group, Action<int> goTo)
    {
        Title = Label(group.Category);
        Count = group.Findings.Count;
        Issues = group.Findings
            .Select(finding => new QaIssueViewModel(finding.Issue, finding.SegmentNumber, () => goTo(finding.SegmentNumber)))
            .ToList();
    }

    public string Title { get; }

    public int Count { get; }

    public IReadOnlyList<QaIssueViewModel> Issues { get; }

    private static string Label(QaCategory category) => category switch
    {
        QaCategory.EmptyTarget => "Vazio/não traduzido",
        QaCategory.Numbers => "Números",
        QaCategory.Tags => "Tags",
        QaCategory.Punctuation => "Pontuação",
        QaCategory.Terminology => "Terminologia",
        QaCategory.Date => "Datas",
        _ => category.ToString()
    };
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
