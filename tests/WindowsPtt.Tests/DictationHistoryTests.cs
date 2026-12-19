using WindowsPtt.Services;

namespace WindowsPtt.Tests;

public sealed class DictationHistoryTests
{
    [Fact]
    public void EstimateSubtractsElapsedTimeAndNeverGoesNegative()
    {
        // Eight words take 6 seconds to type at 80 wpm; dictating them took 2.
        var result = new DictationResult(DateTimeOffset.UtcNow, "one two three four five six seven eight", 2, true);
        Assert.Equal(8, result.Words);
        Assert.Equal(4, result.SavedSeconds);
        Assert.Equal(0, (result with { ElapsedSeconds = 20 }).SavedSeconds);
    }

    [Fact]
    public void HistorySurvivesReloadAndClear()
    {
        using var directory = new TestDirectory();
        var path = directory.GetPath("history.json");
        var history = new DictationHistory(path);
        var result = new DictationResult(DateTimeOffset.UtcNow, "Keep this failed paste", 3, false);

        history.Add(result);
        Assert.Equal(result, Assert.Single(new DictationHistory(path).Items));
        history.Clear();
        Assert.Empty(new DictationHistory(path).Items);
    }

    [Fact]
    public void UnreadableHistoryPreservesOriginalUntilExplicitClear()
    {
        using var directory = new TestDirectory();
        var path = directory.GetPath("history.json");
        File.WriteAllText(path, "broken json");
        var history = new DictationHistory(path);

        Assert.NotNull(history.LoadError);
        Assert.Throws<IOException>(() => history.Add(new DictationResult(DateTimeOffset.UtcNow, "new words", 1, true)));
        Assert.Equal("broken json", File.ReadAllText(path));
        history.Clear();
        Assert.Null(history.LoadError);
        Assert.Empty(new DictationHistory(path).Items);
    }
}
