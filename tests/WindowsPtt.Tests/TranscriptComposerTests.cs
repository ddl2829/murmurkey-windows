using WindowsPtt.Config;
using WindowsPtt.Services;

namespace WindowsPtt.Tests;

public sealed class TranscriptComposerTests
{
    [Fact]
    public void ScreenshotPathsAreInsertedWhereTheyWereTaken()
    {
        var text = TranscriptComposer.Compose(
            ["Look at this error.", "[BLANK_AUDIO]", "And compare it with this one."],
            [@"C:\shots\one.png", @"C:\shots\two.png"],
            TranscriptDictionary.Empty);

        Assert.Equal(@"Look at this error. C:\shots\one.png C:\shots\two.png And compare it with this one.", text);
    }

    [Fact]
    public void DictionaryAppliesToSpeechButNotToScreenshotPaths()
    {
        var dictionary = new TranscriptDictionary([new DictionaryEntry { Heard = "shots", Replacement = "SHOTS" }]);

        var text = TranscriptComposer.Compose(["two shots", ""], [@"C:\shots\a.png"], dictionary);

        Assert.Equal(@"two SHOTS C:\shots\a.png", text);
    }

    [Fact]
    public void SilenceWithoutScreenshotsComposesToNothing()
    {
        Assert.Equal(string.Empty, TranscriptComposer.Compose(["[BLANK_AUDIO]"], [], TranscriptDictionary.Empty));
    }
}
