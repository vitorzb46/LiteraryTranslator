using LiteraryTranslator.Services;
using Xunit;

namespace LiteraryTranslator.Tests;

public class ClipboardSearchPrefillTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FreshSingleLine_IsUsed()
    {
        Assert.True(ClipboardSearchPrefill.ShouldPrefill("moor", Now.AddSeconds(-30), Now));
    }

    [Fact]
    public void OldText_IsNotUsed()
    {
        Assert.False(ClipboardSearchPrefill.ShouldPrefill("moor", Now.AddMinutes(-3), Now));
    }

    [Fact]
    public void MultiLineOrBlank_IsNotUsed()
    {
        Assert.False(ClipboardSearchPrefill.ShouldPrefill("moor\ncharneco", Now, Now));
        Assert.False(ClipboardSearchPrefill.ShouldPrefill("  ", Now, Now));
    }
}
