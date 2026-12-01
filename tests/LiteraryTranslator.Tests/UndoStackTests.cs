using LiteraryTranslator.Core.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class UndoStackTests
{
    [Fact]
    public void UndoAndRedo_RestorePreviousText()
    {
        var stack = new UndoStack();
        var t0 = DateTimeOffset.UtcNow;

        stack.Reset("a");
        stack.Record("a b", t0);
        stack.Record("a b c", t0 + TimeSpan.FromSeconds(5));

        Assert.True(stack.CanUndo);
        Assert.Equal("a b", stack.Undo());
        Assert.Equal("a", stack.Undo());
        Assert.False(stack.CanUndo);

        Assert.True(stack.CanRedo);
        Assert.Equal("a b", stack.Redo());
    }

    [Fact]
    public void TypingWithinCoalesceWindowBecomesOneUndoStep()
    {
        var stack = new UndoStack();
        var t0 = DateTimeOffset.UtcNow;

        stack.Reset(string.Empty);
        stack.Record("a", t0);
        stack.Record("ab", t0 + TimeSpan.FromMilliseconds(100));

        Assert.Equal("ab", stack.Current);
        Assert.Equal(string.Empty, stack.Undo());
    }

    [Fact]
    public void Reset_ClearsHistory()
    {
        var stack = new UndoStack();
        var t0 = DateTimeOffset.UtcNow;

        stack.Record("x", t0);
        stack.Reset("novo");

        Assert.False(stack.CanUndo);
        Assert.False(stack.CanRedo);
        Assert.Equal("novo", stack.Current);
    }
}
