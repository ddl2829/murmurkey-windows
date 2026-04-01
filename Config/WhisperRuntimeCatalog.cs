namespace WindowsPtt.Config;

public static class WhisperRuntimeCatalog
{
    public const string ReleaseVersion = "v1.8.4";
    public const string AssetName = "whisper-bin-x64.zip";

    public static string GetDefaultExecutablePath()
    {
        return Path.Combine(GetInstallDirectory(), "Release", "whisper-cli.exe");
    }

    public static string GetInstallDirectory()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(appData, "WindowsPtt", "Runtime", "whisper.cpp", ReleaseVersion);
    }

    public static string GetDownloadUrl()
    {
        return $"https://github.com/ggml-org/whisper.cpp/releases/download/{ReleaseVersion}/{AssetName}";
    }
}
