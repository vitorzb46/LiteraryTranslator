using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class AutosaveCoordinatorTests
{
    [Fact]
    public void Debounce_DefaultsAreWithinTwoSecondGuarantee()
    {
        Assert.True(AutosaveSettings.IsValidDebounce(AutosaveSettings.DefaultDebounceMs));
        Assert.True(AutosaveSettings.DefaultDebounceMs <= AutosaveSettings.MaxDebounceMs);
        Assert.True(AutosaveSettings.MaxDebounceMs <= 2000);
        Assert.False(AutosaveSettings.IsValidDebounce(499));
        Assert.False(AutosaveSettings.IsValidDebounce(2001));
    }

    [Fact]
    public void Schedule_RaisesSavingWhilePending()
    {
        var timer = new ManualTimer();
        var coordinator = new AutosaveCoordinator(1500, timer);
        AutosaveState? lastState = null;
        coordinator.StateChanged += (_, state) => lastState = state;

        coordinator.Schedule(() => Task.CompletedTask);

        Assert.Equal(AutosaveState.Saving, lastState);
        Assert.True(coordinator.HasPendingSave);
    }

    [Fact]
    public async Task Flush_WritesPendingSaveImmediately()
    {
        var timer = new ManualTimer();
        var coordinator = new AutosaveCoordinator(1500, timer);
        var saves = 0;

        coordinator.Schedule(() =>
        {
            saves++;
            return Task.CompletedTask;
        });

        await coordinator.FlushAsync();

        Assert.Equal(1, saves);
        Assert.False(coordinator.HasPendingSave);
    }

    [Fact]
    public async Task Flush_WithNothingPendingDoesNothing()
    {
        var timer = new ManualTimer();
        var coordinator = new AutosaveCoordinator(1500, timer);
        var saves = 0;

        await coordinator.FlushAsync();

        Assert.Equal(0, saves);
    }

    [Fact]
    public async Task Debounce_TimerFiresTheSave()
    {
        var timer = new ManualTimer();
        var coordinator = new AutosaveCoordinator(1500, timer);
        var saves = 0;

        coordinator.Schedule(() =>
        {
            saves++;
            return Task.CompletedTask;
        });

        timer.Fire();
        await Task.Yield();

        Assert.Equal(1, saves);
    }

    [Fact]
    public async Task Schedule_TwiceKeepsOnlyTheLatestSave()
    {
        var timer = new ManualTimer();
        var coordinator = new AutosaveCoordinator(1500, timer);
        var secondSaves = 0;
        var firstSaves = 0;

        coordinator.Schedule(() => { firstSaves++; return Task.CompletedTask; });
        coordinator.Schedule(() => { secondSaves++; return Task.CompletedTask; });

        timer.Fire();
        await Task.Yield();

        Assert.Equal(0, firstSaves);
        Assert.Equal(1, secondSaves);
    }

    [Fact]
    public async Task Flush_ReportsErrorWhenSaveThrows()
    {
        var timer = new ManualTimer();
        var coordinator = new AutosaveCoordinator(1500, timer);
        AutosaveState? lastState = null;
        coordinator.StateChanged += (_, state) => lastState = state;

        coordinator.Schedule(() => throw new InvalidOperationException("boom"));
        await coordinator.FlushAsync();

        Assert.Equal(AutosaveState.Error, lastState);
    }

    private sealed class ManualTimer : IAutosaveTimer
    {
        private Action? _callback;

        public void Schedule(TimeSpan delay, Action callback) => _callback = callback;

        public void Cancel() => _callback = null;

        public void Fire() => _callback?.Invoke();
    }
}
