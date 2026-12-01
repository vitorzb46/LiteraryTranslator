namespace LiteraryTranslator.Core.Services;

/// <summary>
/// Per-segment in-memory undo/redo history. Autosave writes the segment row and never
/// touches this stack; navigating to a segment calls <see cref="Reset"/>.
/// </summary>
public sealed class UndoStack
{
    private readonly Stack<string> _undo = new();
    private readonly Stack<string> _redo = new();
    private readonly TimeSpan _coalesceWindow;
    private string _current = string.Empty;
    private DateTimeOffset? _lastRecordAt;

    public UndoStack(TimeSpan? coalesceWindow = null)
        => _coalesceWindow = coalesceWindow ?? TimeSpan.FromMilliseconds(800);

    public string Current => _current;

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public void Reset(string text)
    {
        _undo.Clear();
        _redo.Clear();
        _current = text ?? string.Empty;
        _lastRecordAt = null;
    }

    public void Record(string text, DateTimeOffset now)
    {
        text ??= string.Empty;
        if (text == _current)
        {
            return;
        }

        // Typing appends within the window coalesce into one undo step.
        if (_lastRecordAt is not null &&
            now - _lastRecordAt.Value <= _coalesceWindow &&
            IsSimpleAppend(_current, text))
        {
            _current = text;
            _lastRecordAt = now;
            return;
        }

        _undo.Push(_current);
        _redo.Clear();
        _current = text;
        _lastRecordAt = now;
    }

    public string? Undo()
    {
        if (_undo.Count == 0)
        {
            return null;
        }

        _redo.Push(_current);
        _current = _undo.Pop();
        _lastRecordAt = null;
        return _current;
    }

    public string? Redo()
    {
        if (_redo.Count == 0)
        {
            return null;
        }

        _undo.Push(_current);
        _current = _redo.Pop();
        _lastRecordAt = null;
        return _current;
    }

    private static bool IsSimpleAppend(string previous, string current)
        => current.Length == previous.Length + 1 &&
           current.StartsWith(previous, StringComparison.Ordinal);
}
