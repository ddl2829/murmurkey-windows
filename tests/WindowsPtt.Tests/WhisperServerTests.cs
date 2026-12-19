using WindowsPtt.Services;

namespace WindowsPtt.Tests;

public sealed class WhisperServerTests
{
    [Theory]
    [InlineData(1.0, 384)]   // short clips use the minimum window
    [InlineData(8.3, 576)]   // 10.3 s with margin = 515 frames, rounded up to 576
    [InlineData(27.0, 1472)]
    public void AudioContextCoversTheClipPlusMargin(double seconds, int expected)
    {
        Assert.Equal(expected, WhisperServer.GetAudioContext(TimeSpan.FromSeconds(seconds)));
    }

    [Theory]
    [InlineData(28.0)]
    [InlineData(95.0)]
    public void ClipsNearOrPastThirtySecondsUseTheFullWindow(double seconds)
    {
        Assert.Equal(0, WhisperServer.GetAudioContext(TimeSpan.FromSeconds(seconds)));
    }
}
