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
    private const int _maxRetries = 3;
    private static readonly TimeSpan _retryDelay = TimeSpan.FromSeconds(2);
    private readonly Lock _gate = new();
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
            _timer.Cancel();
        }

        Raise(AutosaveState.Saving);

        // Retry loop: try up to MaxRetries times with a delay before failing.
        for (int attempt = 0; attempt <= _maxRetries; attempt++)
        {
            try
            {
                await save();

                bool completed;
                lock (_gate)
                {
                    completed = save == _pendingSave;
                    if (completed)
                    {
                        _dirty = false;
                        _pendingSave = null;
                    }
                }

                // If a newer save replaced this one during the await, the timer will handle it.
                Raise(completed ? AutosaveState.Saved : AutosaveState.Saving);
                return;
            }
            catch
            {
                if (attempt == _maxRetries)
                {
                    // Max retries reached. Keep _dirty and _pendingSave intact so data isn't lost.
                    Raise(AutosaveState.Error);
                    return;
                }

                await Task.Delay(_retryDelay);

                lock (_gate)
                {
                    if (!_dirty) return;

                    // If a newer save was scheduled during the delay, switch to it and reset retries.
                    if (save != _pendingSave && _pendingSave != null)
                    {
                        save = _pendingSave;
                        attempt = -1; 
                    }
                }
            }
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