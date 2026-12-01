namespace LiteraryTranslator.Core.Services;

public enum AutosaveState
{
    Idle,
    Saving,
    Saved,
    Error
}

public interface IAutosaveTimer
{
    void Schedule(TimeSpan delay, Action callback);

    void Cancel();
}

/// <summary>
/// The single owner of "when is the current segment written".
/// Debounce fires the save; navigation, close and translation flush it synchronously.
/// </summary>
public sealed class AutosaveCoordinator : IDisposable
{
    private readonly object _gate = new();
    private readonly IAutosaveTimer _timer;
    private Func<Task>? _pendingSave;
    private bool _dirty;

    public AutosaveCoordinator(int debounceMilliseconds, IAutosaveTimer timer)
    {
        Debounce = TimeSpan.FromMilliseconds(debounceMilliseconds);
        _timer = timer;
    }

    public TimeSpan Debounce { get; private set; }

    public AutosaveState State { get; private set; } = AutosaveState.Idle;

    public event EventHandler<AutosaveState>? StateChanged;

    public bool HasPendingSave
    {
        get
        {
            lock (_gate)
            {
                return _dirty;
            }
        }
    }

    public void UpdateDebounce(TimeSpan debounce) => Debounce = debounce;

    public void Schedule(Func<Task> save)
    {
        lock (_gate)
        {
            _pendingSave = save;
            _dirty = true;
        }

        // Criterion 29: while there is an unsaved change, the hint shows "Salvando…".
        Raise(AutosaveState.Saving);
        _timer.Schedule(Debounce, Fire);
    }

    public async Task FlushAsync()
    {
        Func<Task>? save;
        lock (_gate)
        {
            if (!_dirty || _pendingSave is null)
            {
                return;
            }

            save = _pendingSave;
            _dirty = false;
            _pendingSave = null;
            _timer.Cancel();
        }

        Raise(AutosaveState.Saving);
        try
        {
            await save();

            bool stillDirty;
            lock (_gate)
            {
                stillDirty = _dirty;
            }

            // A keystroke during the save keeps the hint at "Salvando…" (criterion 29).
            Raise(stillDirty ? AutosaveState.Saving : AutosaveState.Saved);
        }
        catch
        {
            Raise(AutosaveState.Error);
        }
    }

    public void Dispose() => _timer.Cancel();

    private void Fire() => _ = FlushAsync();

    private void Raise(AutosaveState state)
    {
        State = state;
        StateChanged?.Invoke(this, state);
    }
}

/// <summary>Default timer backed by <see cref="System.Threading.Timer"/>.</summary>
public sealed class ThreadingTimerAutosaveTimer : IAutosaveTimer
{
    private Timer? _timer;

    public void Schedule(TimeSpan delay, Action callback)
    {
        _timer?.Dispose();
        _timer = new Timer(_ => callback(), null, delay, Timeout.InfiniteTimeSpan);
    }

    public void Cancel()
    {
        _timer?.Dispose();
        _timer = null;
    }
}
