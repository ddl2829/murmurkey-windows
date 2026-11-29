using WindowsPtt.Services;

namespace WindowsPtt.Tests;

public sealed class TranscriptFilterTests
{
    [Theory]
    [InlineData("[BLANK_AUDIO]")]
    [InlineData(" (music) \n[ Silence ]")]
    [InlineData("...")]
    [InlineData("")]
    public void MarkerOnlyOrEmptyOutputIsNotPasted(string transcript)
    {
        Assert.False(TranscriptFilter.TryGetPasteableText(transcript, out _));
    }

    [Fact]
    public void MarkerLinesAreDroppedAndSpeechLinesJoined()
    {
        Assert.True(TranscriptFilter.TryGetPasteableText("[MUSIC]\r\n Hello   there\n(laughs)\nfriend ", out var text));
        Assert.Equal("Hello there friend", text);
    }
}
