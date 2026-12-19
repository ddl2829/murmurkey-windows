using WindowsPtt.Services;

namespace WindowsPtt.Tests;

public sealed class WakePhraseTests
{
    private static readonly WakePhrase Start = new(WakePhrase.DefaultStart);

    [Theory]
    [InlineData(" Start transcription.", "")]
    [InlineData("Okay, start transcription.", "")]
    [InlineData("Start transcription, write an email to Sam about the launch.", "write an email to Sam about the launch.")]
    [InlineData("START TRANSCRIBING! Dear team", "Dear team")]
    [InlineData("Start transcript. Notes for Monday", "Notes for Monday")]
    public void FindsTheStartPhraseDespiteSmallMishearings(string heard, string expectedAfter)
    {
        Assert.True(Start.TryFind(heard, out var after));
        Assert.Equal(expectedAfter, after);
    }

    [Theory]
    [InlineData("We should start the transcription service tomorrow.")]
    [InlineData("Restart transcription later.")]
    [InlineData("Stop transcription.")]
    [InlineData("Thank you.")]
    public void IgnoresOtherSpeech(string heard)
    {
        Assert.False(Start.TryFind(heard, out _));
    }

    [Theory]
    [InlineData("Hey murmur key, draft a reply.", "draft a reply.")]
    [InlineData("Hey MurmurKey. Draft a reply.", "Draft a reply.")]
    public void CustomPhrasesMatchWhenWhisperSplitsOrMergesAWord(string heard, string expectedAfter)
    {
        var phrase = new WakePhrase("Hey MurmurKey");

        Assert.True(phrase.TryFind(heard, out var after));
        Assert.Equal(expectedAfter, after);
    }

    [Fact]
    public void TrimsTheStopPhraseAndAnythingAfterIt()
    {
        var stop = new WakePhrase(WakePhrase.DefaultStop);
        const string heard = "And that is everything, stop transcription. Thank you.";

        Assert.True(stop.IsIn(heard));
        Assert.Equal("And that is everything", stop.TrimFrom(heard));
        Assert.Equal("Nothing to stop here.", stop.TrimFrom("Nothing to stop here."));
    }

    [Fact]
    public void AnEmptyPhraseNeverMatches()
    {
        Assert.True(new WakePhrase(" ,. ").IsEmpty);
        Assert.False(new WakePhrase("").IsIn("anything at all"));
    }
}