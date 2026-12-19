using WindowsPtt.Config;
using WindowsPtt.Services;

namespace WindowsPtt.Tests;

public sealed class SpokenCommandsTests
{
    private static string Lines(params string[] lines) => string.Join(Environment.NewLine, lines);

    [Theory]
    [InlineData("Hello. New line. How are you?", "Hello.|How are you?")]
    [InlineData("hello, new line, how are you", "hello,|How are you")]
    [InlineData("Dear Sam, new paragraph. Thanks for the notes.", "Dear Sam,||Thanks for the notes.")]
    public void LineCommandsBreakTheText(string spoken, string expected)
    {
        Assert.Equal(Lines(expected.Split('|')), SpokenCommands.Apply(spoken));
    }

    [Theory]
    [InlineData("I'll meet at five. Scratch that. I'll meet at six.", "I'll meet at six.")]
    [InlineData("First point. Second point. Scratch that. Third point.", "First point. Third point.")]
    [InlineData("Send it to Alex, scratch that, send it to Sam.", "Send it to Sam.")]
    [InlineData("Scratch that.", "")]
    public void ScratchThatDeletesWhatWasJustSaid(string spoken, string expected)
    {
        Assert.Equal(expected, SpokenCommands.Apply(spoken));
    }

    [Fact]
    public void ScratchThatRemovesTheLineBeforeABreak()
    {
        Assert.Equal(Lines("Keep this."), SpokenCommands.Apply("Keep this. New line. Drop this. Scratch that."));
    }

    [Fact]
    public void CommandWordsInsideOtherWordsAreLeftAlone()
    {
        Assert.Equal("The newline character and a renewed line.", SpokenCommands.Apply("The newline character and a renewed line."));
    }

    [Fact]
    public void ComposerAppliesCommandsOnlyWhenEnabled()
    {
        string[] segments = ["Wrong. Scratch that. Right."];

        Assert.Equal("Right.", TranscriptComposer.Compose(segments, [], TranscriptDictionary.Empty, spokenCommands: true));
        Assert.Equal("Wrong. Scratch that. Right.", TranscriptComposer.Compose(segments, [], TranscriptDictionary.Empty, spokenCommands: false));
    }

    [Fact]
    public void ScratchThatNeverReachesBackPastAScreenshot()
    {
        var text = TranscriptComposer.Compose(["Look here.", "Scratch that. Done."], [@"C:\shots\a.png"], TranscriptDictionary.Empty, spokenCommands: true);

        Assert.Equal(@"Look here. C:\shots\a.png Done.", text);
    }
}