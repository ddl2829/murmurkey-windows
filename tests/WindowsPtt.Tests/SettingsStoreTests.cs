using WindowsPtt.Config;

namespace WindowsPtt.Tests;

public sealed class SettingsStoreTests
{
    [Fact]
    public void SavedSettingsRoundTrip()
    {
        using var directory = new TestDirectory();
        var store = new SettingsStore(directory.Path);
        store.Save(new AppSettings { Hotkey = "Control+Shift+D", AutoDownloadModel = false });

        var loaded = new SettingsStore(directory.Path).Load();

        Assert.Equal("Control+Shift+D", loaded.Hotkey);
        Assert.False(loaded.AutoDownloadModel);
        Assert.False(File.Exists(store.FilePath + ".tmp"));
    }

    [Fact]
    public void UnreadableSettingsAreReportedAndPreserved()
    {
        using var directory = new TestDirectory();
        var store = new SettingsStore(directory.Path);
        File.WriteAllText(store.FilePath, "{ not json");

        var loaded = store.Load();

        Assert.NotNull(store.LoadError);
        Assert.True(loaded.AutoDownloadModel);
        Assert.NotNull(store.PreservedCorruptFilePath);
        Assert.Equal("{ not json", File.ReadAllText(store.PreservedCorruptFilePath!));
    }

    [Fact]
    public void MissingSettingsOnALaterLoadClearsThePreviousLoadError()
    {
        using var directory = new TestDirectory();
        var store = new SettingsStore(directory.Path);
        File.WriteAllText(store.FilePath, "{ not json");
        store.Load();
        Assert.NotNull(store.LoadError);

        File.Delete(store.FilePath);
        var loaded = store.Load();

        Assert.Null(store.LoadError);
        Assert.Null(store.PreservedCorruptFilePath);
        Assert.True(loaded.AutoDownloadModel);
    }
}
