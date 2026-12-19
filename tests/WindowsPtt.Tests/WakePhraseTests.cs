using WindowsPtt.Services;

namespace WindowsPtt.Tests;

public sealed class WakePhraseTests
{
    [Theory]
    [InlineData(" Start transcription.", "")]
    [InlineData("Okay, start transcription.", "")]
    [InlineData("Start transcription, write an email to Sam about the launch.", "write an email to Sam about the launch.")]
    [InlineData("start dictating. Dear team", "Dear team")]
    public void FindsTheStartPhraseAndWhatFollowsIt(string heard, string expectedAfter)
    {
        Assert.True(WakePhrase.TryFindStart(heard, out var after));
        Assert.Equal(expectedAfter, after);
    }

    [Theory]
    [InlineData("We should start the transcription service tomorrow.")]
    [InlineData("Restart transcription later.")]
    [InlineData("Thank you.")]
    public void IgnoresSpeechWithoutTheStartPhrase(string heard)
    {
        Assert.False(WakePhrase.TryFindStart(heard, out _));
    }

    [Fact]
    public void TrimsTheStopPhraseAndAnythingAfterIt()
    {
        const string heard = "And that is everything, stop transcription. Thank you.";

        Assert.True(WakePhrase.ContainsStop(heard));
        Assert.Equal("And that is everything", WakePhrase.TrimAtStop(heard));
        Assert.Equal("Nothing to stop here.", WakePhrase.TrimAtStop("Nothing to stop here."));
    }
}