using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class AutosaveCoordinatorTests
{
    private sealed class ManualTimer : IAutosaveTimer
    {
        public void Schedule(TimeSpan delay, Action callback)
        {
        }

        public void Cancel()
        {
        }
    }

    [Fact]
    public async Task FlushAsync_ReturnsFalseAndKeepsThePendingSaveWhenItFails()
    {
        var coordinator = new AutosaveCoordinator(1000, new ManualTimer(), TimeSpan.Zero);
        coordinator.Schedule(() => Task.FromException(new IOException("disk")));

        Assert.False(await coordinator.FlushAsync());
        Assert.True(coordinator.HasPendingSave);

        coordinator.Schedule(() => Task.CompletedTask);
        Assert.True(await coordinator.FlushAsync());
        Assert.False(coordinator.HasPendingSave);
    }

    [Fact]
    public async Task FlushAsync_WithNoPendingSave_ReturnsTrue()
    {
        var coordinator = new AutosaveCoordinator(1000, new ManualTimer(), TimeSpan.Zero);

        Assert.True(await coordinator.FlushAsync());
        Assert.False(coordinator.HasPendingSave);
    }
}
