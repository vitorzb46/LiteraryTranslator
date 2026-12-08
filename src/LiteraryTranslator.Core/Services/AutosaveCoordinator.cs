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
    private const int MaxAttempts = 3;
    private static readonly TimeSpan DefaultRetryDelay = TimeSpan.FromSeconds(2);

    private readonly Lock _gate = new();
    private readonly IAutosaveTimer _timer;
    private readonly TimeSpan _retryDelay;
    private Func<Task>? _pendingSave;
    private bool _dirty;

    public AutosaveCoordinator(int debounceMilliseconds, IAutosaveTimer timer, TimeSpan? retryDelay = null)
    {
        Debounce = TimeSpan.FromMilliseconds(debounceMilliseconds);
        _timer = timer;
        _retryDelay = retryDelay ?? DefaultRetryDelay;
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

    /// <summary>
    /// Synchronous, single-attempt flush used on close/leave so the UI never waits on a retry
    /// backoff. On failure the pending save is kept and the next Schedule/Flush retries it.
    /// </summary>
    public bool FlushOnce()
    {
        Func<Task>? save;
        lock (_gate)
        {
            if (!_dirty || _pendingSave is null)
            {
                return true;
            }

            save = _pendingSave;
            _timer.Cancel();
        }

        Raise(AutosaveState.Saving);
        try
        {
            save().GetAwaiter().GetResult();
            lock (_gate)
            {
                if (ReferenceEquals(save, _pendingSave))
                {
                    _dirty = false;
                    _pendingSave = null;
                }
            }

            Raise(AutosaveState.Saved);
            return true;
        }
        catch
        {
            Raise(AutosaveState.Error);
            return false;
        }
    }

    /// <summary>
    /// Asynchronous flush with a bounded retry: up to three attempts spaced by the retry delay.
    /// Keeping this array-safe means the timer path and the async navigation path both retry,
    /// while <see cref="FlushOnce"/> stays immediate.
    /// </summary>
    public async Task<bool> FlushAsync()
    {
        Func<Task>? save;
        lock (_gate)
        {
            if (!_dirty || _pendingSave is null)
            {
                return true;
            }

            save = _pendingSave;
            _timer.Cancel();
        }

        Raise(AutosaveState.Saving);

        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            try
            {
                await save();

                bool completed;
                lock (_gate)
                {
                    completed = ReferenceEquals(save, _pendingSave);
                    if (completed)
                    {
                        _dirty = false;
                        _pendingSave = null;
                    }
                }

                // A newer save replaced this one during the await; the timer will handle it.
                Raise(completed ? AutosaveState.Saved : AutosaveState.Saving);
                return true;
            }
            catch
            {
                if (attempt == MaxAttempts - 1)
                {
                    // Keep _dirty and _pendingSave intact so the text is not lost.
                    Raise(AutosaveState.Error);
                    return false;
                }

                await Task.Delay(_retryDelay);

                lock (_gate)
                {
                    if (!_dirty)
                    {
                        return true;
                    }

                    // A newer save arrived during the delay: switch to it and restart the budget.
                    if (!ReferenceEquals(save, _pendingSave) && _pendingSave is not null)
                    {
                        save = _pendingSave;
                        attempt = -1;
                    }
                }
            }
        }

        return false;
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
