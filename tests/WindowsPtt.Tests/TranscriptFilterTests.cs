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

    [Theory]
    [InlineData("I'd rather the text come through [BLANK_AUDIO] as one stream.", "I'd rather the text come through as one stream.")]
    [InlineData("So... I paused here … and kept going...", "So I paused here and kept going")]
    [InlineData("Ship it [laughs], then [MUSIC].", "Ship it, then.")]
    [InlineData("Call (555) 123-4567 about the .NET 10 move (after QA).", "Call (555) 123-4567 about the .NET 10 move (after QA).")]
    public void BracketMarkersAndPauseEllipsesAreRemovedButSpeechIsKept(string transcript, string expected)
    {
        Assert.True(TranscriptFilter.TryGetPasteableText(transcript, out var text));
        Assert.Equal(expected, text);
    }
}
