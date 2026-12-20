using WindowsPtt.Interop;

namespace WindowsPtt.Tests;

public sealed class HotkeyGestureTests
{
    [Theory]
    [InlineData("RControlKey", "Right Ctrl")]
    [InlineData("Control+Shift+D", "Ctrl + Shift + D")]
    [InlineData("alt+space", "Alt + Space")]
    public void ParsedHotkeysHaveFriendlyNamesAndRoundTrip(string stored, string display)
    {
        var gesture = HotkeyGesture.Parse(stored);

        Assert.Equal(display, gesture.ToDisplayString());
        Assert.Equal(display, HotkeyGesture.Parse(gesture.ToString()).ToDisplayString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("Control")]
    [InlineData("Control+Shift")]
    [InlineData("None")]
    public void HotkeysWithoutAUsablePrimaryKeyAreRejected(string stored)
    {
        Assert.Throws<InvalidOperationException>(() => HotkeyGesture.Parse(stored));
    }
}
