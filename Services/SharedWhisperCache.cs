using System.Runtime.InteropServices;
using WindowsPtt.Config;

namespace WindowsPtt.Services;

/// <summary>
/// ClaudeDive keeps the same whisper.cpp release and Whisper models under its own LocalAppData
/// folder. Before downloading either, MurmurKey reuses ClaudeDive's copy by hard-linking it into
/// its own folder: no second download, no extra disk space, and each app keeps working if the
/// other is removed. ClaudeDive does the same with MurmurKey's copies.
/// </summary>
internal static class SharedWhisperCache
{
    private static readonly string ClaudeDiveRoot =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudeDive");

    public static string ClaudeDiveModelPath(string modelName) =>
        Path.Combine(ClaudeDiveRoot, "Models", $"ggml-{WhisperModelCatalog.Normalize(modelName)}.bin");

    public static string ClaudeDiveRuntimeDirectory() =>
        Path.Combine(ClaudeDiveRoot, "Runtime", "whisper.cpp", WhisperRuntimeCatalog.ReleaseVersion);

    /// <summary>Hard-link (or, across disks, copy) <paramref name="source"/> to <paramref name="destination"/>.</summary>
    public static bool TryShareFile(string source, string destination, AppLogger? logger = null)
    {
        if (!File.Exists(source))
        {
            return false;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            if (!CreateHardLink(destination, source, IntPtr.Zero))
            {
                File.Copy(source, destination, overwrite: false);
            }

            return true;
        }
        catch (IOException ex)
        {
            logger?.Info($"Could not reuse '{source}': {ex.Message}");
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            logger?.Info($"Could not reuse '{source}': {ex.Message}");
            return false;
        }
    }

    /// <summary>Share every file under <paramref name="sourceDirectory"/>, keeping the folder layout.</summary>
    public static bool TryShareDirectory(string sourceDirectory, string destinationDirectory, AppLogger? logger = null)
    {
        if (!Directory.Exists(sourceDirectory))
        {
            return false;
        }

        foreach (var file in Directory.EnumerateFiles(sourceDirectory, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(destinationDirectory, Path.GetRelativePath(sourceDirectory, file));
            if (!File.Exists(target) && !TryShareFile(file, target, logger))
            {
                return false;
            }
        }

        return true;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateHardLink(string lpFileName, string lpExistingFileName, IntPtr lpSecurityAttributes);
}
