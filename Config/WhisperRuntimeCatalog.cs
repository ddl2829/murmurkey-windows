namespace WindowsPtt.Config;

public static class WhisperRuntimeCatalog
{
    /// <summary>The whisper.cpp release MurmurKey installs; it also names the install folder.</summary>
    public const string ReleaseVersion = "v1.9.6";

    /// <summary>
    /// The GitHub release tag that carries <see cref="ReleaseVersion"/>'s Windows binaries. Since
    /// v1.9, whisper.cpp publishes binaries on the matching build tag, not on the version tag.
    /// </summary>
    public const string BuildTag = "b5907";

    public const string AssetName = "whisper-bin-x64.zip";

    public static string GetDefaultExecutablePath()
    {
        return Path.Combine(GetInstallDirectory(), "Release", "whisper-cli.exe");
    }

    public static string GetInstallDirectory()
    {
        return Path.Combine(GetRuntimesDirectory(), ReleaseVersion);
    }

    public static string GetDownloadUrl()
    {
        return $"https://github.com/ggml-org/whisper.cpp/releases/download/{BuildTag}/{AssetName}";
    }

    /// <summary>
    /// Whether <paramref name="path"/> is whisper-cli.exe inside any MurmurKey-managed runtime
    /// folder, of this or an earlier release, as opposed to a path the user chose.
    /// </summary>
    public static bool IsManagedExecutablePath(string path)
    {
        var release = Path.GetDirectoryName(path);
        var version = release is null ? null : Path.GetDirectoryName(release);
        return string.Equals(Path.GetFileName(path), "whisper-cli.exe", StringComparison.OrdinalIgnoreCase)
            && string.Equals(Path.GetFileName(release), "Release", StringComparison.OrdinalIgnoreCase)
            && version is not null
            && string.Equals(Path.GetDirectoryName(version), GetRuntimesDirectory(), StringComparison.OrdinalIgnoreCase);
    }

    private static string GetRuntimesDirectory()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(appData, "MurmurKey", "Runtime", "whisper.cpp");
    }
}
