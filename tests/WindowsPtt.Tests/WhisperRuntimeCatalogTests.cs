using WindowsPtt.Config;

namespace WindowsPtt.Tests;

public sealed class WhisperRuntimeCatalogTests
{
    private static readonly string Runtimes = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MurmurKey", "Runtime", "whisper.cpp");

    [Fact]
    public void EarlierManagedReleaseIsRecognizedSoSettingsMoveToTheCurrentOne()
    {
        Assert.True(WhisperRuntimeCatalog.IsManagedExecutablePath(Path.Combine(Runtimes, "v1.8.4", "Release", "whisper-cli.exe")));
    }

    [Theory]
    [InlineData(@"C:\whisper.cpp\build\bin\Release\whisper-cli.exe")]
    [InlineData(@"D:\tools\whisper\Release\whisper-cli.exe")]
    public void UserChosenPathIsLeftAlone(string path)
    {
        Assert.False(WhisperRuntimeCatalog.IsManagedExecutablePath(path));
    }

    [Fact]
    public void OtherFilesInAManagedFolderAreNotTheExecutable()
    {
        Assert.False(WhisperRuntimeCatalog.IsManagedExecutablePath(Path.Combine(Runtimes, "v1.8.4", "Release", "whisper-server.exe")));
    }
}
