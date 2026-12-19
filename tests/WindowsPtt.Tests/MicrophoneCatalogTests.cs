using WindowsPtt.Services;

namespace WindowsPtt.Tests;

public sealed class MicrophoneCatalogTests
{
    private static readonly string[] Connected = ["Microphone (Realtek Audio)", "Headset (Arctis 7)"];

    [Fact]
    public void FindsTheSavedMicrophoneByNameIgnoringCase()
    {
        Assert.Equal(1, MicrophoneCatalog.Resolve(Connected, "headset (arctis 7)", out var found));
        Assert.True(found);
    }

    [Fact]
    public void EmptySelectionUsesTheWindowsDefault()
    {
        Assert.Equal(MicrophoneCatalog.DefaultDevice, MicrophoneCatalog.Resolve(Connected, "", out var found));
        Assert.True(found);
    }

    [Fact]
    public void UnpluggedMicrophoneFallsBackToTheDefaultAndReportsIt()
    {
        Assert.Equal(MicrophoneCatalog.DefaultDevice, MicrophoneCatalog.Resolve(Connected, "USB Mic", out var found));
        Assert.False(found);
    }
}
